using UnityEditor;
using UnityEngine;

namespace MaterialToolkit
{
    public class MaterialToolkitWindow : EditorWindow
    {
        int _tab;
        SharedContext _ctx;
        ShaderReplaceTab _shaderTab;
        TextureScanTab _scanTab;
        TextureRenameTab _renameTab;
        MaterialFillTab _fillTab;
        TagLayerTab _tagLayerTab;
        AutoProcessTab _autoTab;

        static readonly string[] TabNames = { "Shader 替换", "贴图扫描", "贴图改名", "填充材质球", "Tag/Layer", "一键处理" };

        [MenuItem("Tools/Material Toolkit")]
        static void Open()
        {
            var w = GetWindow<MaterialToolkitWindow>("Material Toolkit");
            w.minSize = new Vector2(560, 440);
        }

        void OnEnable()
        {
            _ctx = new SharedContext();
            _shaderTab = new ShaderReplaceTab();
            _scanTab = new TextureScanTab(_ctx);
            _renameTab = new TextureRenameTab(_ctx);
            _fillTab = new MaterialFillTab(_ctx);
            _tagLayerTab = new TagLayerTab();
            _autoTab = new AutoProcessTab(_ctx);
            _scanTab.OnEnable();
        }

        void OnSelectionChange() => Repaint();

        void OnGUI()
        {
            _tab = GUILayout.Toolbar(_tab, TabNames);
            EditorGUILayout.Space(4);
            switch (_tab)
            {
                case 0: _shaderTab.Draw(); break;
                case 1: _scanTab.Draw(); break;
                case 2: _renameTab.Draw(); break;
                case 3: _fillTab.Draw(); break;
                case 4: _tagLayerTab.Draw(); break;
                case 5: _autoTab.Draw(); break;
            }
        }
    }
}
