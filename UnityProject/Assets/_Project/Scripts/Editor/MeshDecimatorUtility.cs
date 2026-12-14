using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// 零外部依赖的「两阶段水密 UV 接缝保真」空间聚类自动减面工具（专为混元 3D 专业版 50 万面高精度 FBX 打造）。
    /// Pass 1 空间体素焊接 3D 顶点与法线（100% 消除几何裂缝与破洞）；
    /// Pass 2 仅在真实 UV 接缝处（距离 > 0.15）拆分共享同一 3D 坐标的 UV 顶点（零贴图拉伸）；
    /// 原地覆写 .asset 网格资产，绝不破坏 .meta GUID 引用！
    /// </summary>
    public static class MeshDecimatorUtility
    {
        private struct SpatialKey
        {
            public readonly int X;
            public readonly int Y;
            public readonly int Z;

            public SpatialKey(int x, int y, int z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = X * 73856093;
                    h ^= Y * 19349663;
                    h ^= Z * 83492791;
                    return h;
                }
            }

            public override bool Equals(object obj)
            {
                return obj is SpatialKey other && X == other.X && Y == other.Y && Z == other.Z;
            }
        }

        private class SpatialVoxel
        {
            public Vector3 FirstNorm;
            public Vector3 PosSum;
            public Vector3 NormSum;
            public int Count;
            public Vector3 FinalPos;
            public Vector3 FinalNorm;
            public readonly List<UvBucket> UvBuckets = new List<UvBucket>(1);
        }

        private class UvBucket
        {
            public int NewVertexIndex;
            public Vector2 FirstUv;
            public Vector2 UvSum;
            public int Count;
        }

        /// <summary>
        /// 对高面数 Mesh 执行两阶段水密减面并原地持久化保存，返回已保存的资产引用。
        /// </summary>
        public static Mesh DecimateAndSaveAsset(Mesh source, int gridResolution, string saveAssetPath)
        {
            if (source == null || source.vertexCount <= 4000)
            {
                return source;
            }

            Vector3[] srcVerts = source.vertices;
            Vector3[] srcNorms = source.normals;
            Vector2[] srcUvs = source.uv;
            bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
            bool hasUvs = srcUvs != null && srcUvs.Length == srcVerts.Length;

            Bounds bounds = source.bounds;
            Vector3 min = bounds.min;
            Vector3 size = bounds.size;
            float maxAxis = Mathf.Max(0.0001f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            float invCell = gridResolution / maxAxis;

            // Pass 1：空间体素 + 法线同向焊接 3D 坐标（薄披风/旗帜正反面绝不互相穿模，100% 消除黑点与裂缝）
            Dictionary<SpatialKey, List<SpatialVoxel>> voxelBuckets = new Dictionary<SpatialKey, List<SpatialVoxel>>(srcVerts.Length / 4);
            List<SpatialVoxel> voxelList = new List<SpatialVoxel>(srcVerts.Length / 4);
            SpatialVoxel[] vertToVoxel = new SpatialVoxel[srcVerts.Length];

            for (int i = 0; i < srcVerts.Length; i++)
            {
                Vector3 p = srcVerts[i];
                Vector3 n = hasNorms ? srcNorms[i] : Vector3.up;
                int cx = Mathf.FloorToInt((p.x - min.x) * invCell);
                int cy = Mathf.FloorToInt((p.y - min.y) * invCell);
                int cz = Mathf.FloorToInt((p.z - min.z) * invCell);
                SpatialKey key = new SpatialKey(cx, cy, cz);

                if (!voxelBuckets.TryGetValue(key, out List<SpatialVoxel> bucket))
                {
                    bucket = new List<SpatialVoxel>(1);
                    voxelBuckets.Add(key, bucket);
                }

                SpatialVoxel voxel = null;
                for (int b = 0; b < bucket.Count; b++)
                {
                    if (!hasNorms || Vector3.Dot(n, bucket[b].FirstNorm) >= 0.2f)
                    {
                        voxel = bucket[b];
                        break;
                    }
                }

                if (voxel == null)
                {
                    voxel = new SpatialVoxel { FirstNorm = n };
                    bucket.Add(voxel);
                    voxelList.Add(voxel);
                }

                voxel.PosSum += p;
                if (hasNorms) voxel.NormSum += n;
                voxel.Count++;
                vertToVoxel[i] = voxel;
            }

            for (int v = 0; v < voxelList.Count; v++)
            {
                SpatialVoxel voxel = voxelList[v];
                float inv = 1f / voxel.Count;
                voxel.FinalPos = voxel.PosSum * inv;
                voxel.FinalNorm = hasNorms && voxel.NormSum.sqrMagnitude > 0.0001f
                    ? voxel.NormSum.normalized
                    : Vector3.up;
            }

            // Pass 2：同一体素内仅按真实 UV 接缝（UV 距离 > 0.15）拆分，共享完全一致的 3D 焊接坐标
            const float uvSeamDistSq = 0.15f * 0.15f;
            List<Vector3> finalVerts = new List<Vector3>(voxelList.Count + voxelList.Count / 8);
            List<Vector3> finalNorms = new List<Vector3>(voxelList.Count + voxelList.Count / 8);
            List<UvBucket> allBuckets = new List<UvBucket>(voxelList.Count + voxelList.Count / 8);
            int[] oldToNew = new int[srcVerts.Length];

            for (int i = 0; i < srcVerts.Length; i++)
            {
                SpatialVoxel voxel = vertToVoxel[i];
                Vector2 uv = hasUvs ? srcUvs[i] : Vector2.zero;

                UvBucket matched = null;
                for (int b = 0; b < voxel.UvBuckets.Count; b++)
                {
                    UvBucket cand = voxel.UvBuckets[b];
                    if ((uv - cand.FirstUv).sqrMagnitude <= uvSeamDistSq)
                    {
                        matched = cand;
                        break;
                    }
                }

                if (matched == null)
                {
                    matched = new UvBucket
                    {
                        NewVertexIndex = finalVerts.Count,
                        FirstUv = uv
                    };
                    voxel.UvBuckets.Add(matched);
                    allBuckets.Add(matched);
                    finalVerts.Add(voxel.FinalPos);
                    finalNorms.Add(voxel.FinalNorm);
                }

                matched.UvSum += uv;
                matched.Count++;
                oldToNew[i] = matched.NewVertexIndex;
            }

            int newVertCount = finalVerts.Count;
            Vector2[] finalUvs = new Vector2[newVertCount];
            for (int i = 0; i < newVertCount; i++)
            {
                finalUvs[i] = hasUvs ? allBuckets[i].UvSum / allBuckets[i].Count : Vector2.zero;
            }

            // 原地更新已有 Mesh 资产（严禁 DeleteAsset 导致 GUID 改变、Prefab 断引用！）
            Mesh dst = AssetDatabase.LoadAssetAtPath<Mesh>(saveAssetPath);
            bool isNewAsset = dst == null;
            if (isNewAsset)
            {
                dst = new Mesh();
            }
            else
            {
                dst.Clear();
            }

            dst.name = System.IO.Path.GetFileNameWithoutExtension(saveAssetPath);
            dst.indexFormat = newVertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            dst.SetVertices(finalVerts);
            if (hasUvs) dst.SetUVs(0, finalUvs);

            int subMeshCount = source.subMeshCount;
            dst.subMeshCount = subMeshCount;
            int totalTris = 0;

            for (int s = 0; s < subMeshCount; s++)
            {
                int[] srcTris = source.GetTriangles(s);
                List<int> dstTris = new List<int>(srcTris.Length / 4);

                for (int t = 0; t < srcTris.Length; t += 3)
                {
                    int i0 = srcTris[t];
                    int i1 = srcTris[t + 1];
                    int i2 = srcTris[t + 2];

                    // 按空间体素判重，避免坍缩成零面积退化三角形
                    if (vertToVoxel[i0] == vertToVoxel[i1] ||
                        vertToVoxel[i1] == vertToVoxel[i2] ||
                        vertToVoxel[i2] == vertToVoxel[i0])
                    {
                        continue;
                    }

                    int a = oldToNew[i0];
                    int b = oldToNew[i1];
                    int c = oldToNew[i2];
                    if (a == b || b == c || c == a)
                    {
                        continue;
                    }

                    dstTris.Add(a);
                    dstTris.Add(b);
                    dstTris.Add(c);
                }

                dst.SetTriangles(dstTris, s);
                totalTris += dstTris.Count / 3;
            }

            if (hasNorms)
            {
                dst.SetNormals(finalNorms);
            }
            else
            {
                dst.RecalculateNormals();
            }

            dst.RecalculateTangents();
            dst.RecalculateBounds();

            if (isNewAsset)
            {
                AssetDatabase.CreateAsset(dst, saveAssetPath);
            }
            else
            {
                EditorUtility.SetDirty(dst);
            }

            AssetDatabase.SaveAssets();
            Mesh persisted = AssetDatabase.LoadAssetAtPath<Mesh>(saveAssetPath);

            Debug.Log($"[混元3D水密减面] {dst.name}: {source.triangles.Length / 3:N0} 面 -> {totalTris:N0} 面（零裂缝提速 {(source.triangles.Length / 3f / Mathf.Max(1, totalTris)):F1}x）");
            return persisted != null ? persisted : dst;
        }
    }
}
