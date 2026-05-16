using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MaterialToolkit
{
    enum TexType { BaseColor, Normal, Metallic, AO, Height, Emission, Roughness, Transparency, Unknown }

    [Serializable] class PresetData
    {
        public string presetName = "Default";
        public List<SuffixRuleEntry> suffixRules = new();
        public List<OutputNameEntry> outputNames = new();
    }
    [Serializable] class SuffixRuleEntry { public string suffix = ""; public int type; }
    [Serializable] class OutputNameEntry { public int type; public string outputSuffix = ""; }

    class TexInfo
    {
        public string assetPath;
        public string nameNoExt;
        public string baseName;
        public string suffix;
        public TexType type;
        public bool include = true;
    }

    class MatFillInfo
    {
        public Material material;
        public string matchedGroupName;
        public Dictionary<TexType, Texture2D> matched = new();
    }

    class SharedContext
    {
        public List<TexInfo> textures = new();
        public Dictionary<string, List<TexInfo>> groups = new();
        public Dictionary<string, TexType> suffixMap = new();
        public Dictionary<TexType, string> outputSuffixes = new();
        public bool scanDone;
    }

    static class TexRules
    {
        public static readonly (string suffix, TexType type)[] BuiltIn =
        {
            ("base_color", TexType.BaseColor), ("basecolor", TexType.BaseColor),
            ("albedo", TexType.BaseColor), ("diffuse", TexType.BaseColor), ("diff", TexType.BaseColor),
            ("color", TexType.BaseColor), ("col", TexType.BaseColor),
            ("a", TexType.BaseColor), ("d", TexType.BaseColor),

            ("normal", TexType.Normal), ("norm", TexType.Normal), ("nrm", TexType.Normal),
            ("bump", TexType.Normal), ("n", TexType.Normal),

            ("metallic", TexType.Metallic), ("metalness", TexType.Metallic),
            ("met", TexType.Metallic), ("m", TexType.Metallic),

            ("occlusion", TexType.AO), ("occ", TexType.AO), ("ao", TexType.AO),

            ("height", TexType.Height), ("displacement", TexType.Height),
            ("disp", TexType.Height), ("h", TexType.Height),

            ("emission", TexType.Emission), ("emissive", TexType.Emission),
            ("emit", TexType.Emission), ("e", TexType.Emission),

            ("roughness", TexType.Roughness), ("smoothness", TexType.Roughness),
            ("smooth", TexType.Roughness), ("rough", TexType.Roughness), ("gloss", TexType.Roughness),

            ("transparency", TexType.Transparency), ("opacity", TexType.Transparency),
            ("trans", TexType.Transparency), ("alpha", TexType.Transparency),
        };

        public static readonly Dictionary<TexType, string> DefaultOutput = new()
        {
            {TexType.BaseColor,"BaseColor"}, {TexType.Normal,"Normal"}, {TexType.Metallic,"Metallic"},
            {TexType.AO,"AO"}, {TexType.Height,"Height"}, {TexType.Emission,"Emission"},
            {TexType.Roughness,"Roughness"}, {TexType.Transparency,"Transparency"},
        };

        public static readonly Dictionary<TexType, string> URPLitProps = new()
        {
            {TexType.BaseColor,"_BaseMap"}, {TexType.Normal,"_BumpMap"},
            {TexType.Metallic,"_MetallicGlossMap"}, {TexType.AO,"_OcclusionMap"},
            {TexType.Height,"_ParallaxMap"}, {TexType.Emission,"_EmissionMap"},
        };

        public static readonly Dictionary<TexType, string> StandardProps = new()
        {
            {TexType.BaseColor,"_MainTex"}, {TexType.Normal,"_BumpMap"},
            {TexType.Metallic,"_MetallicGlossMap"}, {TexType.AO,"_OcclusionMap"},
            {TexType.Height,"_ParallaxMap"}, {TexType.Emission,"_EmissionMap"},
        };

        public static readonly (string src, string dst)[] TexMigrations =
        {
            ("_MainTex",          "_BaseMap"),
            ("_BaseMap",          "_MainTex"),
            ("_Albedo",           "_BaseMap"),
            ("_Albedo",           "_MainTex"),
            ("_BumpMap",          "_BumpMap"),
            ("_NormalMap",        "_BumpMap"),
            ("_EmissionMap",      "_EmissionMap"),
            ("_MetallicGlossMap", "_MetallicGlossMap"),
            ("_OcclusionMap",     "_OcclusionMap"),
            ("_ParallaxMap",      "_ParallaxMap"),
        };

        public static readonly (string src, string dst)[] ColorMigrations =
        {
            ("_Color",            "_BaseColor"),
            ("_BaseColor",        "_Color"),
            ("_EmissionColor",    "_EmissionColor"),
        };

        public static readonly (string src, string dst)[] FloatMigrations =
        {
            ("_BumpScale",         "_BumpScale"),
            ("_NormalScale",       "_BumpScale"),
            ("_Metallic",          "_Metallic"),
            ("_Glossiness",        "_Smoothness"),
            ("_GlossMapScale",     "_Smoothness"),
            ("_Smoothness",        "_Glossiness"),
            ("_OcclusionStrength", "_OcclusionStrength"),
            ("_Parallax",          "_Parallax"),
        };

        public static readonly (string src, string dst)[] PropertyMigrations =
        {
            ("_MainTex",           "_BaseMap"),
            ("_Color",             "_BaseColor"),
            ("_BumpMap",           "_BumpMap"),
            ("_BumpScale",         "_BumpScale"),
            ("_EmissionMap",       "_EmissionMap"),
            ("_EmissionColor",     "_EmissionColor"),
            ("_MetallicGlossMap",  "_MetallicGlossMap"),
            ("_Metallic",          "_Metallic"),
            ("_Glossiness",        "_Smoothness"),
            ("_GlossMapScale",     "_Smoothness"),
            ("_OcclusionMap",      "_OcclusionMap"),
            ("_OcclusionStrength", "_OcclusionStrength"),
            ("_ParallaxMap",       "_ParallaxMap"),
            ("_Parallax",          "_Parallax"),
            ("_BaseMap",           "_MainTex"),
            ("_BaseColor",         "_Color"),
            ("_Smoothness",        "_Glossiness"),
            ("_Albedo",            "_BaseMap"),
            ("_Albedo",            "_MainTex"),
            ("_NormalMap",         "_BumpMap"),
            ("_NormalScale",       "_BumpScale"),
        };

        public static (string baseName, string suffix) ExtractSuffix(string name, HashSet<string> allNames)
        {
            if (allNames.Any(n => n != name && n.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase)))
                return (name, "");

            foreach (var (known, _) in BuiltIn.OrderByDescending(r => r.suffix.Length))
            {
                string ending = "_" + known;
                if (name.EndsWith(ending, StringComparison.OrdinalIgnoreCase) && name.Length > ending.Length)
                    return (name.Substring(0, name.Length - ending.Length),
                            name.Substring(name.Length - known.Length));
            }

            int idx = name.LastIndexOf('_');
            if (idx > 0)
            {
                string potentialSuffix = name.Substring(idx + 1);
                if (potentialSuffix.Length > 0 && !potentialSuffix.All(char.IsDigit))
                    return (name.Substring(0, idx), potentialSuffix);
            }

            return (name, "");
        }

        public static TexType GuessType(string suffix)
        {
            if (string.IsNullOrEmpty(suffix)) return TexType.BaseColor;
            foreach (var (known, type) in BuiltIn)
                if (suffix.Equals(known, StringComparison.OrdinalIgnoreCase))
                    return type;
            return TexType.Unknown;
        }

        public static Dictionary<TexType, string> GetPropertyMap(Material mat)
        {
            if (mat.shader != null && mat.shader.name.Contains("Universal"))
                return URPLitProps;
            return StandardProps;
        }

        public static (string groupName, Dictionary<string, string> group) FindTexGroup(
            string matName,
            Dictionary<string, Dictionary<string, string>> texGroups,
            HashSet<string> allTexNames)
        {
            if (texGroups.TryGetValue(matName, out var exact))
                return (matName, exact);

            var (matBase, _) = ExtractSuffix(matName, allTexNames);
            if (matBase != matName && texGroups.TryGetValue(matBase, out var stripped))
                return (matBase, stripped);

            string candidate = matName;
            while (true)
            {
                int idx = candidate.LastIndexOf('_');
                if (idx <= 0) break;
                candidate = candidate.Substring(0, idx);
                if (texGroups.TryGetValue(candidate, out var partial))
                    return (candidate, partial);
            }

            foreach (var kv in texGroups)
            {
                if (matName.StartsWith(kv.Key + "_", StringComparison.OrdinalIgnoreCase) ||
                    kv.Key.StartsWith(matName + "_", StringComparison.OrdinalIgnoreCase))
                    return (kv.Key, kv.Value);
            }

            return (null, null);
        }

        public static Dictionary<TexType, Texture2D> MatchTexSlots(
            Material mat,
            Dictionary<string, string> texGroup,
            Dictionary<string, TexType> suffixOverrides)
        {
            var result = new Dictionary<TexType, Texture2D>();
            var propMap = GetPropertyMap(mat);
            foreach (var kv in propMap)
            {
                foreach (var texEntry in texGroup)
                {
                    var suffType = GuessType(texEntry.Key);
                    if (suffixOverrides != null && suffixOverrides.TryGetValue(texEntry.Key, out var ov))
                        suffType = ov;
                    if (suffType == kv.Key)
                    {
                        var tex = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(texEntry.Value);
                        if (tex != null) result[kv.Key] = tex;
                        break;
                    }
                }
            }
            return result;
        }

        public static void MigrateShader(UnityEngine.Material mat, UnityEngine.Shader newShader)
        {
            int stdMode = -1;
            if (mat.HasProperty("_Mode"))
                stdMode = (int)mat.GetFloat("_Mode");
            else if (mat.GetTag("RenderType", false) == "TransparentCutout")
                stdMode = 1;
            else if (mat.GetTag("RenderType", false) == "Transparent")
                stdMode = 3;

            float savedCutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;

            int urpSurface = -1;
            int urpAlphaClip = -1;
            if (mat.HasProperty("_Surface"))
                urpSurface = (int)mat.GetFloat("_Surface");
            if (mat.HasProperty("_AlphaClip"))
                urpAlphaClip = (int)mat.GetFloat("_AlphaClip");

            var savedTex = new Dictionary<string, UnityEngine.Texture>();
            foreach (var (src, _) in TexMigrations)
            {
                if (!mat.HasProperty(src)) continue;
                var t = mat.GetTexture(src);
                if (t != null) savedTex.TryAdd(src, t);
            }

            var savedCol = new Dictionary<string, UnityEngine.Color>();
            foreach (var (src, _) in ColorMigrations)
            {
                if (!mat.HasProperty(src)) continue;
                var c = mat.GetColor(src);
                c.a = UnityEngine.Mathf.Max(c.a, 1f);
                savedCol.TryAdd(src, c);
            }

            var savedFloat = new Dictionary<string, float>();
            foreach (var (src, _) in FloatMigrations)
            {
                if (!mat.HasProperty(src)) continue;
                savedFloat.TryAdd(src, mat.GetFloat(src));
            }

            mat.shader = newShader;

            foreach (var (src, dst) in TexMigrations)
            {
                if (!mat.HasProperty(dst)) continue;
                if (mat.GetTexture(dst) != null) continue;
                if (savedTex.TryGetValue(src, out var t)) mat.SetTexture(dst, t);
            }

            foreach (var (src, dst) in ColorMigrations)
            {
                if (!mat.HasProperty(dst)) continue;
                if (savedCol.TryGetValue(src, out var c)) mat.SetColor(dst, c);
            }

            foreach (var (src, dst) in FloatMigrations)
            {
                if (!mat.HasProperty(dst)) continue;
                if (savedFloat.TryGetValue(src, out var f)) mat.SetFloat(dst, f);
            }

            MigrateRenderMode(mat, stdMode, savedCutoff, urpSurface, urpAlphaClip);
            EnableKeywordsForTextures(mat);
        }

        static void MigrateRenderMode(UnityEngine.Material mat, int stdMode, float cutoff, int urpSurface, int urpAlphaClip)
        {
            bool toURP = mat.shader != null && mat.shader.name.Contains("Universal");
            bool toStd = mat.shader != null && mat.shader.name.Contains("Standard");

            if (toURP && stdMode >= 0)
            {
                switch (stdMode)
                {
                    case 0: SetURPMode(mat, 0, false, cutoff); break;
                    case 1: SetURPMode(mat, 0, true, cutoff); break;
                    case 2: SetURPMode(mat, 1, false, cutoff); break;
                    case 3: SetURPMode(mat, 1, false, cutoff); break;
                }
            }
            else if (toStd && urpSurface >= 0)
            {
                if (urpSurface == 0 && urpAlphaClip == 1) SetStandardMode(mat, 1, cutoff);
                else if (urpSurface == 1) SetStandardMode(mat, 3, cutoff);
                else SetStandardMode(mat, 0, cutoff);
            }
        }

        static void SetURPMode(UnityEngine.Material mat, int surface, bool alphaClip, float cutoff)
        {
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", surface);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", alphaClip ? 1 : 0);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", cutoff);

            if (alphaClip) mat.EnableKeyword("_ALPHATEST_ON");
            else mat.DisableKeyword("_ALPHATEST_ON");

            if (surface == 1)
            {
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.SetFloat("_ZWrite", 0);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            else
            {
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (alphaClip)
                {
                    mat.SetOverrideTag("RenderType", "TransparentCutout");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                }
                else
                {
                    mat.SetOverrideTag("RenderType", "Opaque");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
                }
                mat.SetFloat("_ZWrite", 1);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            }
        }

        static void SetStandardMode(UnityEngine.Material mat, int mode, float cutoff)
        {
            mat.SetFloat("_Mode", mode);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", cutoff);
            switch (mode)
            {
                case 0:
                    mat.SetOverrideTag("RenderType", "");
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                    mat.SetFloat("_ZWrite", 1);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.DisableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = -1;
                    break;
                case 1:
                    mat.SetOverrideTag("RenderType", "TransparentCutout");
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                    mat.SetFloat("_ZWrite", 1);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.DisableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    break;
                case 3:
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.DisableKeyword("_ALPHABLEND_ON");
                    mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    break;
            }
        }

        public static void EnableKeywordsForTextures(UnityEngine.Material mat)
        {
            if (mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") != null)
                mat.EnableKeyword("_NORMALMAP");
            if (mat.HasProperty("_EmissionMap") && mat.GetTexture("_EmissionMap") != null)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = UnityEngine.MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            if (mat.HasProperty("_MetallicGlossMap") && mat.GetTexture("_MetallicGlossMap") != null)
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            if (mat.HasProperty("_OcclusionMap") && mat.GetTexture("_OcclusionMap") != null)
                mat.EnableKeyword("_OCCLUSIONMAP");
            if (mat.HasProperty("_ParallaxMap") && mat.GetTexture("_ParallaxMap") != null)
                mat.EnableKeyword("_PARALLAXMAP");
        }

        public static void ShowShaderDropdown(System.Action<UnityEngine.Shader> onSelect, UnityEngine.Shader current)
        {
            var menu = new UnityEditor.GenericMenu();
            var shaderNames = UnityEditor.ShaderUtil.GetAllShaderInfo()
                .Select(info => info.name)
                .Where(n => !n.StartsWith("Hidden/"))
                .OrderBy(n => n)
                .ToArray();
            foreach (var name in shaderNames)
            {
                var n = name;
                bool on = current != null && current.name == n;
                menu.AddItem(new UnityEngine.GUIContent(n), on, () => onSelect(UnityEngine.Shader.Find(n)));
            }
            menu.ShowAsContext();
        }

        public static int ReplaceShaders(UnityEngine.Material[] mats, UnityEngine.Shader targetShader)
        {
            UnityEditor.Undo.RecordObjects(mats, "Batch Replace Shader");
            int count = 0;
            foreach (var m in mats)
            {
                if (m.shader != targetShader)
                {
                    MigrateShader(m, targetShader);
                    UnityEditor.EditorUtility.SetDirty(m);
                    count++;
                }
            }
            UnityEditor.AssetDatabase.SaveAssets();
            return count;
        }

        public static void FillMaterialSlots(UnityEngine.Material mat, Dictionary<TexType, UnityEngine.Texture2D> slots)
        {
            var propMap = GetPropertyMap(mat);
            foreach (var kv in slots)
            {
                if (kv.Value == null) continue;
                if (!propMap.TryGetValue(kv.Key, out var propName)) continue;
                if (!mat.HasProperty(propName)) continue;
                mat.SetTexture(propName, kv.Value);
            }
            EnableKeywordsForTextures(mat);
        }
    }
}
