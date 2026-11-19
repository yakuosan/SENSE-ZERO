using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// Blender（Tools/Blender/sz_pipeline.py）が Assets/Art/ に書き出したアセットを自動で使える状態にする。
    ///   1. FBX / テクスチャのインポート設定
    ///   2. マニフェスト（*.sz.json）から URP/Lit マテリアルを生成し FBX に割り当て
    ///   3. コライダー・トリガー・タグ・コンポーネント・参照・Static を設定した Prefab を生成
    ///      → Assets/Prefabs/Generated/&lt;Category&gt;/&lt;Asset&gt;.prefab
    /// 生成 Prefab は再インポートのたびに作り直される（GUID は維持されシーン上の配置は保たれる）。
    /// シーン固有の調整は Prefab ではなくシーン上のインスタンスで行うこと。
    /// </summary>
    public class SZAssetPipeline : AssetPostprocessor
    {
        public const string ArtRoot = "Assets/Art/";
        public const string GeneratedRoot = "Assets/Prefabs/Generated";
        public const string LibraryMaterialDir = "Assets/Art/MaterialLibrary/Materials";
        const string ManifestExt = ".sz.json";

        static readonly HashSet<string> pending = new HashSet<string>();
        static bool scheduled;

        // ─── 1. インポート設定 ────────────────────────────────────────────────
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var mi = (ModelImporter)assetImporter;
            var man = SZManifest.LoadNextTo(assetPath);

            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.importBlendShapes = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            // スイカ割りの暗室では、SonarWireMesh が実行時にメッシュを読んでワイヤーフレーム用に作り直すので、
            // その部屋に入る部品（Suikawari と、天井の観測ユニットの Facility）だけ読めるようにする
            mi.isReadable = man != null && (man.category == "Suikawari" || man.category == "Facility");
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.generateSecondaryUV = man != null && man.generateLightmapUVs;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath);

            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = true;
            ti.compressionQuality = 60;
            ti.anisoLevel = 4;
            ti.alphaIsTransparency = false;

            if (n.EndsWith("_Normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                bool data = n.EndsWith("_MetallicSmoothness") || n.EndsWith("_AO") || n.EndsWith("_Mask");
                ti.sRGBTexture = !data;
                ti.alphaSource = n.EndsWith("_MetallicSmoothness")
                    ? TextureImporterAlphaSource.FromInput
                    : TextureImporterAlphaSource.None;
            }
        }

        // ─── 2/3. マニフェスト処理 ────────────────────────────────────────────
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var p in imported)
            {
                if (!p.StartsWith(ArtRoot)) continue;
                string m = p.EndsWith(ManifestExt) ? p : SZManifest.FindManifestPath(p);
                if (m != null) pending.Add(m);
            }
            if (pending.Count > 0 && !scheduled)
            {
                scheduled = true;
                EditorApplication.delayCall += ProcessPending;
            }
        }

        static void ProcessPending()
        {
            scheduled = false;
            var list = pending.ToList();
            pending.Clear();
            // ライブラリを先に処理する（他アセットがその材質を参照するため）
            foreach (var m in list.OrderBy(x => x.Contains("/MaterialLibrary/") ? 0 : 1))
            {
                try { Process(m); }
                catch (Exception e) { Debug.LogError($"[SZ] {m} の処理に失敗: {e}"); }
            }
        }

        [MenuItem("SenseZero/Asset Pipeline/Rebuild All")]
        public static void RebuildAll()
        {
            var manifests = Directory.GetFiles(ArtRoot, "*" + ManifestExt, SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(x => x.Contains("/MaterialLibrary/") ? 0 : 1).ToList();
            foreach (var m in manifests)
            {
                try { Process(m, reimportIfRemapped: true); }
                catch (Exception e) { Debug.LogError($"[SZ] {m} の処理に失敗: {e}"); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[SZ] Rebuild All 完了: {manifests.Count} manifests");
        }

        /// <summary>1 アセット分の処理。材質を作り、FBX に割り当て、Prefab を作る。</summary>
        public static void Process(string manifestPath, bool reimportIfRemapped = true)
        {
            var man = SZManifest.Load(manifestPath);
            if (man == null) return;
            string dir = Path.GetDirectoryName(manifestPath).Replace('\\', '/');
            bool isLibrary = man.category == "MaterialLibrary";

            var mats = new Dictionary<string, Material>();
            foreach (var md in man.materials)
                mats[md.name] = SZMaterials.CreateOrUpdate(md, dir, isLibrary);

            if (string.IsNullOrEmpty(man.fbx)) return;   // ライブラリのみ
            string fbxPath = $"{dir}/{man.fbx}";
            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null) { Debug.LogWarning($"[SZ] FBX 未インポート: {fbxPath}"); return; }

            // FBX 内の材質を生成材質に差し替え
            var map = mi.GetExternalObjectMap();
            bool changed = false;
            foreach (var kv in mats)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                if (!map.TryGetValue(id, out var cur) || cur != kv.Value)
                {
                    mi.AddRemap(id, kv.Value);
                    changed = true;
                }
            }
            if (changed && reimportIfRemapped)
            {
                mi.SaveAndReimport();   // 同期で再インポートされるので、そのまま Prefab を作れる
            }
            BuildPrefab(man, fbxPath);
        }

        // ─── Prefab 生成 ────────────────────────────────────────────────────────
        static void BuildPrefab(SZManifest man, string fbxPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) return;

            var go = (GameObject)UnityEngine.Object.Instantiate(model);
            go.name = man.asset;
            try
            {
                var byName = new Dictionary<string, Transform>();
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (!byName.ContainsKey(t.name)) byName[t.name] = t;
                byName[man.asset] = go.transform;

                // FBX は平らに書き出されているので、本来の親子関係に組み直す（ワールド位置は保持）
                foreach (var h in man.hierarchy)
                {
                    if (byName.TryGetValue(h.name, out var child) && byName.TryGetValue(h.parent, out var parent))
                        child.SetParent(parent, true);
                    else
                        Debug.LogWarning($"[SZ] {man.asset}: 親子関係 {h.parent}/{h.name} を復元できない");
                }

                foreach (var c in man.colliders) SetupCollider(byName, c);

                foreach (var s in man.sockets)
                {
                    if (string.IsNullOrEmpty(s.prefab) || !byName.TryGetValue(s.name, out var sock)) continue;
                    var p = FindGeneratedPrefab(s.prefab);
                    if (p == null) { Debug.Log($"[SZ] {man.asset}: ソケット {s.name} 用の {s.prefab} は未生成（生成後に Rebuild All で配置されます）"); continue; }
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, sock);
                    // 配置したインスタンスはソケット名から "Sock_" を除いた名前になる（例: Sock_Trashcan → Trashcan）
                    inst.name = s.name.StartsWith("Sock_") ? s.name.Substring(5) : s.name;
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = Quaternion.identity;
                }

                // ソケットに配置した Prefab の中のオブジェクトも参照できるよう、名前表を作り直す
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (!byName.ContainsKey(t.name)) byName[t.name] = t;

                foreach (var cd in man.components) SetupComponent(byName, cd, man.asset);

                if (man.isStatic)
                {
                    var flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic |
                                StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic |
                                StaticEditorFlags.ReflectionProbeStatic;
                    // ソケットに配置した Prefab（動くゴミ箱など）は Static にしない。静的バッチングで動かなくなるため
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                        if (r.enabled && !PrefabUtility.IsPartOfPrefabInstance(r.gameObject))
                            GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
                }

                string outDir = $"{GeneratedRoot}/{man.category}";
                EnsureFolder(outDir);
                string prefabPath = $"{outDir}/{man.asset}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                Debug.Log($"[SZ] Prefab 生成: {prefabPath}（{man.purpose}）");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void SetupCollider(Dictionary<string, Transform> byName, SZManifest.ColliderDef c)
        {
            if (!byName.TryGetValue(c.name, out var t)) { Debug.LogWarning($"[SZ] collider {c.name} が見つからない"); return; }
            var mf = t.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            var mr = t.GetComponent<MeshRenderer>();
            if (mr != null) UnityEngine.Object.DestroyImmediate(mr);

            Collider col;
            Bounds b = mesh != null ? mesh.bounds : new Bounds(Vector3.zero, Vector3.one * 0.1f);
            switch (c.shape)
            {
                case "sphere":
                    var sc = t.gameObject.AddComponent<SphereCollider>();
                    sc.center = b.center; sc.radius = Mathf.Max(b.extents.x, b.extents.y, b.extents.z);
                    col = sc; break;
                case "capsule":
                    var cc = t.gameObject.AddComponent<CapsuleCollider>();
                    cc.center = b.center;
                    var e = b.size;
                    int axis = e.x >= e.y && e.x >= e.z ? 0 : (e.y >= e.z ? 1 : 2);
                    cc.direction = axis;
                    cc.height = e[axis];
                    cc.radius = Mathf.Max(e[(axis + 1) % 3], e[(axis + 2) % 3]) / 2f;
                    col = cc; break;
                case "convex":
                case "mesh":
                    var mc = t.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    mc.convex = c.shape == "convex" || c.trigger;
                    col = mc; break;
                default:
                    var bc = t.gameObject.AddComponent<BoxCollider>();
                    bc.center = b.center; bc.size = b.size;
                    col = bc; break;
            }
            if (mf != null) UnityEngine.Object.DestroyImmediate(mf);
            col.isTrigger = c.trigger;
            if (!string.IsNullOrEmpty(c.tag)) { SZTags.Ensure(c.tag); t.gameObject.tag = c.tag; }
            if (!string.IsNullOrEmpty(c.layer))
            {
                int l = LayerMask.NameToLayer(c.layer);
                if (l >= 0) t.gameObject.layer = l; else Debug.LogWarning($"[SZ] Layer '{c.layer}' が未定義");
            }
        }

        static void SetupComponent(Dictionary<string, Transform> byName, SZManifest.ComponentDef cd, string asset)
        {
            string targetName = string.IsNullOrEmpty(cd.target) ? asset : cd.target;
            if (!byName.TryGetValue(targetName, out var t)) { Debug.LogWarning($"[SZ] component target {targetName} が見つからない"); return; }
            var type = SZReflection.FindType(cd.type);
            if (type == null) { Debug.LogWarning($"[SZ] 型 {cd.type} が見つからない（スクリプト未作成？）"); return; }
            var comp = t.GetComponent(type);          // Unity の偽 null があるため ?? は使わない
            if (comp == null) comp = t.gameObject.AddComponent(type);

            foreach (var kv in cd.values) SZReflection.SetValue(comp, kv.key, kv.value);
            foreach (var r in cd.refs)
            {
                if (r.target.StartsWith("prefab:"))
                {
                    // 生成済み Prefab アセットへの参照（例: GomibakoController.paperBallPrefab）
                    var pf = FindGeneratedPrefab(r.target.Substring(7));
                    if (pf == null) { Debug.LogWarning($"[SZ] {r.target} は未生成（生成後に Rebuild All）"); continue; }
                    SZReflection.SetReference(comp, r.key, pf.transform);
                    continue;
                }
                var names = r.target.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
                var targets = new List<Transform>();
                foreach (var n in names)
                {
                    if (byName.TryGetValue(n, out var rt)) targets.Add(rt);
                    else Debug.LogWarning($"[SZ] 参照先 {n} が見つからない（ソケットの Prefab が未生成なら、生成後に Rebuild All）");
                }
                if (targets.Count == 0) continue;
                SZReflection.SetReferences(comp, r.key, targets);
            }
        }

        static GameObject FindGeneratedPrefab(string name)
        {
            foreach (var g in AssetDatabase.FindAssets($"{name} t:Prefab", new[] { GeneratedRoot }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
            return null;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // マテリアル生成（URP/Lit）
    // ═══════════════════════════════════════════════════════════════════════
    static class SZMaterials
    {
        public static Material CreateOrUpdate(SZManifest.MaterialDef md, string dir, bool fromLibraryManifest)
        {
            bool isLibraryMat = md.library;
            string matDir = isLibraryMat ? SZAssetPipeline.LibraryMaterialDir : $"{dir}/Materials";
            SZAssetPipeline.EnsureFolder(matDir);
            string path = $"{matDir}/{md.name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);

            // 通常アセットからのライブラリ参照は「無ければ数値で仮作成」だけ。M00 が正式版で上書きする。
            if (mat != null && isLibraryMat && !fromLibraryManifest) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new Exception("URP/Lit シェーダーが見つからない（URP 未導入？）");
            bool created = mat == null;
            if (created) mat = new Material(shader) { name = md.name };
            else mat.shader = shader;

            Texture2D Tex(string rel) => string.IsNullOrEmpty(rel) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{rel}");

            mat.SetFloat("_WorkflowMode", 1f);
            var baseMap = Tex(md.baseMap);
            mat.SetTexture("_BaseMap", baseMap);
            Color baseCol = SZReflection.HexColor(md.baseColor, Color.white);
            baseCol.a = md.alpha;
            mat.SetColor("_BaseColor", baseCol);

            var ms = Tex(md.metallicGlossMap);
            mat.SetTexture("_MetallicGlossMap", ms);
            mat.SetFloat("_Metallic", md.metallic);
            mat.SetFloat("_Smoothness", ms != null ? 1f : md.smoothness);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            Keyword(mat, "_METALLICSPECGLOSSMAP", ms != null);

            var nm = Tex(md.normalMap);
            mat.SetTexture("_BumpMap", nm);
            mat.SetFloat("_BumpScale", 1f);
            Keyword(mat, "_NORMALMAP", nm != null);

            var ao = Tex(md.occlusionMap);
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetFloat("_OcclusionStrength", 1f);
            Keyword(mat, "_OCCLUSIONMAP", ao != null);

            var em = Tex(md.emissionMap);
            bool hasEmission = md.emissionControlledByScript || em != null ||
                               (!string.IsNullOrEmpty(md.emissionColor) && md.emissionIntensity > 0f);
            if (hasEmission)
            {
                Color ec = SZReflection.HexColor(string.IsNullOrEmpty(md.emissionColor) ? "#000000" : md.emissionColor, Color.black);
                Color lin = ec.linear * md.emissionIntensity;
                lin.a = 1f;
                mat.SetColor("_EmissionColor", lin.gamma);
                mat.SetTexture("_EmissionMap", em);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = md.emissionControlledByScript
                    ? MaterialGlobalIlluminationFlags.RealtimeEmissive
                    : MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            SetSurface(mat, md.surface, md.doubleSided);

            if (created) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Keyword(Material m, string k, bool on)
        {
            if (on) m.EnableKeyword(k); else m.DisableKeyword(k);
        }

        static void SetSurface(Material m, string surface, bool doubleSided)
        {
            m.SetFloat("_Cull", doubleSided ? (float)CullMode.Off : (float)CullMode.Back);
            m.SetFloat("_AlphaClip", 0f);
            m.DisableKeyword("_ALPHATEST_ON");
            if (surface == "transparent" || surface == "additive")
            {
                bool add = surface == "additive";
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", add ? 2f : 0f);
                m.SetFloat("_SrcBlend", add ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", add ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", add ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetShaderPassEnabled("ShadowCaster", false);
            }
            else
            {
                m.SetFloat("_Surface", 0f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", (float)BlendMode.Zero);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
                m.SetFloat("_ZWrite", 1f);
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Opaque");
                m.renderQueue = -1;
                m.SetShaderPassEnabled("ShadowCaster", true);
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // マニフェスト（sz_pipeline.py が書き出す JSON と同じ形）
    // ═══════════════════════════════════════════════════════════════════════
    [Serializable]
    public class SZManifest
    {
        public int pipelineVersion;
        public string asset, category, targetScene, purpose, fbx;
        public bool isStatic, generateLightmapUVs;
        public int triangles;
        public MaterialDef[] materials = new MaterialDef[0];
        public ColliderDef[] colliders = new ColliderDef[0];
        public SocketDef[] sockets = new SocketDef[0];
        public ComponentDef[] components = new ComponentDef[0];
        public HierarchyDef[] hierarchy = new HierarchyDef[0];

        [Serializable] public class MaterialDef
        {
            public string name, surface = "opaque", baseColor = "#FFFFFF", emissionColor = "";
            public bool library, emissionControlledByScript, doubleSided;
            public float metallic, smoothness = 0.5f, alpha = 1f, emissionIntensity;
            public string baseMap, metallicGlossMap, normalMap, occlusionMap, emissionMap;
        }
        [Serializable] public class ColliderDef { public string name, shape = "box", tag, layer; public bool trigger; }
        [Serializable] public class SocketDef { public string name, prefab; }
        [Serializable] public class HierarchyDef { public string name, parent; }
        [Serializable] public class KV { public string key, value; }
        [Serializable] public class RefDef { public string key, target; }
        [Serializable] public class ComponentDef
        {
            public string target, type;
            public KV[] values = new KV[0];
            public RefDef[] refs = new RefDef[0];
        }

        public static SZManifest Load(string path)
        {
            if (!File.Exists(path)) return null;
            try { return JsonUtility.FromJson<SZManifest>(File.ReadAllText(path)); }
            catch (Exception e) { Debug.LogError($"[SZ] マニフェストの読み込みに失敗 {path}: {e.Message}"); return null; }
        }

        public static string FindManifestPath(string assetPath)
        {
            string dir = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            for (int i = 0; i < 3 && !string.IsNullOrEmpty(dir) && dir.StartsWith("Assets/Art"); i++)
            {
                var found = Directory.GetFiles(dir, "*.sz.json", SearchOption.TopDirectoryOnly);
                if (found.Length > 0) return found[0].Replace('\\', '/');
                dir = Path.GetDirectoryName(dir)?.Replace('\\', '/');
            }
            return null;
        }

        public static SZManifest LoadNextTo(string assetPath)
        {
            var p = FindManifestPath(assetPath);
            return p != null ? Load(p) : null;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // タグ・リフレクション
    // ═══════════════════════════════════════════════════════════════════════
    static class SZTags
    {
        static readonly string[] builtIn = { "Untagged", "Respawn", "Finish", "EditorOnly", "MainCamera", "Player", "GameController" };

        public static void Ensure(string tag)
        {
            if (builtIn.Contains(tag)) return;
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var tags = tm.FindProperty("tags");
            for (int i = 0; i < tags.arraySize; i++)
                if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            tm.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[SZ] タグを追加: {tag}");
        }
    }

    static class SZReflection
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static Type FindType(string name)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(name) ?? asm.GetType("UnityEngine." + name);
                if (t != null && typeof(Component).IsAssignableFrom(t)) return t;
            }
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                var t = types.FirstOrDefault(x => x.Name == name && typeof(Component).IsAssignableFrom(x));
                if (t != null) return t;
            }
            return null;
        }

        static Type MemberType(Type t, string key, out FieldInfo f, out PropertyInfo p)
        {
            f = null; p = null;
            for (var cur = t; cur != null; cur = cur.BaseType)
            {
                f = cur.GetField(key, Flags);
                if (f != null) return f.FieldType;
            }
            p = t.GetProperty(key, Flags);
            return p != null && p.CanWrite ? p.PropertyType : null;
        }

        public static void SetValue(Component c, string key, string raw)
        {
            var mt = MemberType(c.GetType(), key, out var f, out var p);
            if (mt == null) { Debug.LogWarning($"[SZ] {c.GetType().Name}.{key} が見つからない"); return; }
            object v = Parse(raw, mt);
            if (f != null) f.SetValue(c, v); else p.SetValue(c, v);
        }

        /// <summary>配列・List にも対応した参照設定（"A,B,C" のようにカンマ区切りで複数指定）。</summary>
        public static void SetReferences(Component c, string key, List<Transform> targets)
        {
            var mt = MemberType(c.GetType(), key, out var f, out var p);
            if (mt == null) { Debug.LogWarning($"[SZ] {c.GetType().Name}.{key} が見つからない"); return; }
            Type elem = mt.IsArray ? mt.GetElementType()
                      : (mt.IsGenericType && mt.GetGenericTypeDefinition() == typeof(List<>)) ? mt.GetGenericArguments()[0] : null;
            if (elem == null) { SetReference(c, key, targets[0]); return; }
            var list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elem));
            foreach (var t in targets)
            {
                object v = elem == typeof(Transform) ? t : elem == typeof(GameObject) ? (object)t.gameObject : t.GetComponent(elem);
                if (v == null || (v is UnityEngine.Object uo && uo == null)) { Debug.LogWarning($"[SZ] {t.name} に {elem.Name} がない"); continue; }
                list.Add(v);
            }
            object value = list;
            if (mt.IsArray)
            {
                var arr = Array.CreateInstance(elem, list.Count);
                list.CopyTo(arr, 0);
                value = arr;
            }
            if (f != null) f.SetValue(c, value); else p.SetValue(c, value);
        }

        public static void SetReference(Component c, string key, Transform target)
        {
            var mt = MemberType(c.GetType(), key, out var f, out var p);
            if (mt == null) { Debug.LogWarning($"[SZ] {c.GetType().Name}.{key} が見つからない"); return; }
            object v;
            if (mt == typeof(Transform)) v = target;
            else if (mt == typeof(GameObject)) v = target.gameObject;
            else if (typeof(Component).IsAssignableFrom(mt)) v = target.GetComponent(mt);
            else { Debug.LogWarning($"[SZ] {key} は参照型ではない ({mt.Name})"); return; }
            if (v == null || (v is UnityEngine.Object uo && uo == null))
            { Debug.LogWarning($"[SZ] {target.name} に {mt.Name} がない（{c.GetType().Name}.{key}）"); return; }
            if (f != null) f.SetValue(c, v); else p.SetValue(c, v);
        }

        static object Parse(string raw, Type t)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (t.IsArray)
            {
                // 配列は ";" 区切り（例: "#E0453A;#F0A030"、"1,0,0;0,1,0"）
                var parts = raw.Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
                var arr = Array.CreateInstance(t.GetElementType(), parts.Length);
                for (int i = 0; i < parts.Length; i++) arr.SetValue(Parse(parts[i], t.GetElementType()), i);
                return arr;
            }
            if (t == typeof(Vector2))
            {
                var a2 = raw.Split(',').Select(x => float.Parse(x.Trim(), inv)).ToArray();
                return new Vector2(a2[0], a2[1]);
            }
            if (t == typeof(float)) return float.Parse(raw, inv);
            if (t == typeof(int)) return (int)float.Parse(raw, inv);
            if (t == typeof(bool)) return raw == "1" || raw.Equals("true", StringComparison.OrdinalIgnoreCase);
            if (t == typeof(string)) return raw;
            if (t.IsEnum) return Enum.Parse(t, raw, true);
            if (t == typeof(Color)) return HexColor(raw, Color.white);
            if (t == typeof(Vector3))
            {
                var a = raw.Split(',').Select(s => float.Parse(s.Trim(), inv)).ToArray();
                return new Vector3(a[0], a[1], a[2]);
            }
            throw new Exception($"未対応の型 {t.Name}");
        }

        public static Color HexColor(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }
    }
}
