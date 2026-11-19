using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SonarWire シェーダー用に、メッシュを「三角形ごとに頂点を分けて、重心座標を UV3 に持たせた」形に作り直す。
/// 四角形を 2 つの三角形に分けたときの対角線は描かないよう、その辺に向かい合う成分に 1 を足しておく。
/// 対角線の判定：2 つの三角形がほぼ同一平面で、共有する辺が両方の三角形で最も長い辺であること。
/// </summary>
public static class SonarWireMesh
{
    private static readonly Dictionary<Mesh, Mesh> cache = new Dictionary<Mesh, Mesh>();

    public static Mesh Get(Mesh src)
    {
        if (src == null) return null;
        if (cache.TryGetValue(src, out var m) && m != null) return m;
        m = Build(src);
        cache[src] = m;
        return m;
    }

    private struct EdgeKey
    {
        public Vector3Int a, b;
        public EdgeKey(Vector3 p, Vector3 q)
        {
            var ka = Q(p); var kb = Q(q);
            bool swap = ka.x > kb.x || (ka.x == kb.x && (ka.y > kb.y || (ka.y == kb.y && ka.z > kb.z)));
            a = swap ? kb : ka; b = swap ? ka : kb;
        }
        static Vector3Int Q(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x * 10000f), Mathf.RoundToInt(v.y * 10000f), Mathf.RoundToInt(v.z * 10000f));
    }

    private static Mesh Build(Mesh src)
    {
        if (!src.isReadable)
        {
            Debug.LogWarning($"[Sonar] {src.name} は Read/Write が無効なので、ワイヤーフレームにできません");
            return src;
        }
        var verts = src.vertices;
        int subCount = src.subMeshCount;

        // 全三角形を集める（面の法線と、各辺の長さ）
        var tris = new List<int[]>();
        var subOf = new List<int>();
        for (int s = 0; s < subCount; s++)
        {
            var idx = src.GetTriangles(s);
            for (int i = 0; i < idx.Length; i += 3)
            {
                tris.Add(new[] { idx[i], idx[i + 1], idx[i + 2] });
                subOf.Add(s);
            }
        }
        int n = tris.Count;
        var normals = new Vector3[n];
        var longest = new int[n];          // 最も長い辺に向かい合う頂点の番号（0..2）
        var edgeOwners = new Dictionary<EdgeKey, List<int>>();
        for (int t = 0; t < n; t++)
        {
            Vector3 p0 = verts[tris[t][0]], p1 = verts[tris[t][1]], p2 = verts[tris[t][2]];
            normals[t] = Vector3.Cross(p1 - p0, p2 - p0).normalized;
            float l0 = (p2 - p1).sqrMagnitude, l1 = (p0 - p2).sqrMagnitude, l2 = (p1 - p0).sqrMagnitude;
            longest[t] = (l0 >= l1 && l0 >= l2) ? 0 : (l1 >= l2 ? 1 : 2);
            for (int k = 0; k < 3; k++)
            {
                var key = new EdgeKey(verts[tris[t][(k + 1) % 3]], verts[tris[t][(k + 2) % 3]]);
                if (!edgeOwners.TryGetValue(key, out var list)) edgeOwners[key] = list = new List<int>(2);
                list.Add(t);
            }
        }

        // 新しいメッシュ：三角形ごとに 3 頂点
        var outV = new Vector3[n * 3];
        var outN = new Vector3[n * 3];
        var outB = new Vector3[n * 3];
        var subIdx = new List<int>[subCount];
        for (int s = 0; s < subCount; s++) subIdx[s] = new List<int>();
        for (int t = 0; t < n; t++)
        {
            // 最も長い辺が対角線なら隠す
            Vector3 hide = Vector3.zero;
            int k = longest[t];
            var key = new EdgeKey(verts[tris[t][(k + 1) % 3]], verts[tris[t][(k + 2) % 3]]);
            if (edgeOwners.TryGetValue(key, out var owners) && owners.Count == 2)
            {
                int other = owners[0] == t ? owners[1] : owners[0];
                var ok = new EdgeKey(verts[tris[other][(longest[other] + 1) % 3]], verts[tris[other][(longest[other] + 2) % 3]]);
                bool sameEdge = ok.a == key.a && ok.b == key.b;
                if (sameEdge && Vector3.Dot(normals[t], normals[other]) > 0.98f)
                    hide[k] = 1f;
            }
            for (int c = 0; c < 3; c++)
            {
                int o = t * 3 + c;
                outV[o] = verts[tris[t][c]];
                outN[o] = normals[t];
                var b = Vector3.zero; b[c] = 1f;
                outB[o] = b + hide;
                subIdx[subOf[t]].Add(o);
            }
        }

        var m = new Mesh { name = src.name + "_SonarWire" };
        if (outV.Length > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.vertices = outV;
        m.normals = outN;
        m.SetUVs(3, new List<Vector3>(outB));
        m.subMeshCount = subCount;
        for (int s = 0; s < subCount; s++) m.SetTriangles(subIdx[s], s);
        m.RecalculateBounds();
        return m;
    }
}
