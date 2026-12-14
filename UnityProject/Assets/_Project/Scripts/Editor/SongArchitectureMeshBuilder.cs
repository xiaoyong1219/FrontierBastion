using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// 宋元古建精雕网格生成器（零外部模型依赖）：
    /// 1. 宋式凹曲坡面 + 四角飞檐翘角 + 鸱吻屋脊的歇山/庑殿瓦顶（彻底告别平顶方块屋顶！）
    /// 2. 宋式六角宫灯网格（取代所有发光黄球灯笼）
    /// 3. 宋式旋转曲面三足/高台青铜火鼎网格（取代圆柱铁盆）
    /// 4. 石券半圆拱门门额网格（为瓮城与主城门赋予真实宋元城关拱券轮廓）
    /// </summary>
    public static class SongArchitectureMeshBuilder
    {
        private const string Folder = ProceduralFrontierArtBuilder.GeneratedArtFolder;

        /// <summary>
        /// 生成归一化（底部跨度 -0.5~+0.5，总高 0~1）的宋式飞檐翘角歇山屋顶网格。
        /// 任意建筑只需按 (宽, 高, 深) 缩放即可获得优美的宋代凹曲瓦顶与翘角飞檐！
        /// </summary>
        public static Mesh EnsureSongCurvedRoofMesh()
        {
            string path = $"{Folder}/Mesh_SongCurvedRoof.asset";
            Mesh mesh = LoadOrCreateMesh(path, "Mesh_SongCurvedRoof");

            const int segX = 16;
            const int segZ = 16;
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            // 1. 屋顶上坡面（凹曲坡度 + 四角优雅上翘飞檐 + 顶脊收拢）
            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = iz / (float)segZ;
                float z = vz - 0.5f;
                for (int ix = 0; ix <= segX; ix++)
                {
                    float ux = ix / (float)segX;
                    float x = ux - 0.5f;

                    float y = EvaluateSongRoofSurfaceY(x, z);
                    // 四角微微向外舒展，增强“如鸟斯革、如翚斯飞”的宋式飞檐张力
                    float cornerFactor = Mathf.Clamp01((Mathf.Abs(x) - 0.25f) * 4f) * Mathf.Clamp01((Mathf.Abs(z) - 0.25f) * 4f);
                    float outX = x * (1f + cornerFactor * 0.08f);
                    float outZ = z * (1f + cornerFactor * 0.08f);

                    verts.Add(new Vector3(outX, y, outZ));
                    uvs.Add(new Vector2(ux * 3f, vz * 3f));
                }
            }

            int stride = segX + 1;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int bl = iz * stride + ix;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;
                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            }

            // 2. 屋檐底面封口与檐口厚度（仰视城楼时不露纸片空洞）
            int bottomOffset = verts.Count;
            const float eaveThickness = 0.08f;
            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = iz / (float)segZ;
                float z = vz - 0.5f;
                for (int ix = 0; ix <= segX; ix++)
                {
                    float ux = ix / (float)segX;
                    float x = ux - 0.5f;
                    float y = EvaluateSongRoofSurfaceY(x, z) - eaveThickness;
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(ux * 2f, vz * 2f));
                }
            }
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int bl = bottomOffset + iz * stride + ix;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;
                    // 反向绕序朝下
                    tris.Add(bl); tris.Add(tr); tris.Add(tl);
                    tris.Add(bl); tris.Add(br); tris.Add(tr);
                }
            }

            // 封合四条檐口垂边
            StitchEdge(tris, 0, bottomOffset, 1, segX + 1, false);
            StitchEdge(tris, segZ * stride, bottomOffset + segZ * stride, 1, segX + 1, true);
            StitchEdge(tris, 0, bottomOffset, stride, segZ + 1, true);
            StitchEdge(tris, segX, bottomOffset + segX, stride, segZ + 1, false);

            // 3. 顶部正脊与两端翘起鸱吻（Chiwen Finials）
            AddBoxSubMesh(verts, uvs, tris, new Vector3(0f, 0.94f, 0f), new Vector3(0.56f, 0.14f, 0.09f));
            AddBoxSubMesh(verts, uvs, tris, new Vector3(-0.29f, 1.04f, 0f), new Vector3(0.06f, 0.22f, 0.08f));
            AddBoxSubMesh(verts, uvs, tris, new Vector3(0.29f, 1.04f, 0f), new Vector3(0.06f, 0.22f, 0.08f));

            FinalizeMesh(mesh, verts, uvs, tris);
            return mesh;
        }

        private static float EvaluateSongRoofSurfaceY(float x, float z)
        {
            float ax = Mathf.Abs(x) * 2f; // 0..1
            float az = Mathf.Abs(z) * 2f; // 0..1

            // 歇山/庑殿屋脊：X 轴中央段（ax <= 0.45）平直，向前后左右四坡垂落
            float ridgeX = Mathf.Clamp01((ax - 0.42f) / 0.58f);
            float slopeDist = Mathf.Max(az, ridgeX);

            // 宋代经典凹曲举折屋面曲线（靠近屋脊陡峭，靠近檐口平缓）
            float concaveSlope = Mathf.Pow(1f - slopeDist, 1.48f) * 0.88f;

            // 四角飞檐优雅上翘（Corner Upturn）
            float cornerLift = Mathf.Pow(ax, 3.2f) * Mathf.Pow(az, 3.2f) * 0.24f;
            float eaveEdgeLift = Mathf.Pow(slopeDist, 4.0f) * 0.05f;

            return concaveSlope + cornerLift + eaveEdgeLift;
        }

        /// <summary>
        /// 生成宋式六角宫灯网格（上下木盖 + 中段微鼓灯笼体，彻底替代发光黄球）。
        /// </summary>
        public static Mesh EnsureSongLanternMesh()
        {
            string path = $"{Folder}/Mesh_SongPalaceLantern.asset";
            Mesh mesh = LoadOrCreateMesh(path, "Mesh_SongPalaceLantern");

            float[] ringY = { -0.50f, -0.38f, -0.26f, 0.00f, 0.26f, 0.38f, 0.50f };
            float[] ringR = { 0.08f, 0.26f, 0.36f, 0.44f, 0.36f, 0.26f, 0.10f };
            BuildLatheMesh(mesh, ringY, ringR, sides: 6);
            return mesh;
        }

        /// <summary>
        /// 生成宋式高台青铜/黑铁火鼎网格（外扩底座 + 束腰 + 鼓腹火盆 + 宽沿外唇）。
        /// </summary>
        public static Mesh EnsureBronzeCauldronMesh()
        {
            string path = $"{Folder}/Mesh_BronzeCauldron.asset";
            Mesh mesh = LoadOrCreateMesh(path, "Mesh_BronzeCauldron");

            float[] ringY = { 0.00f, 0.14f, 0.32f, 0.52f, 0.78f, 0.94f, 1.00f, 0.82f };
            float[] ringR = { 0.62f, 0.56f, 0.34f, 0.48f, 0.66f, 0.74f, 0.64f, 0.50f };
            BuildLatheMesh(mesh, ringY, ringR, sides: 12);
            return mesh;
        }

        /// <summary>
        /// 生成半圆券石拱门洞网格（宽 1，高 1，厚 1，中央留出优雅的半圆拱门通道）。
        /// </summary>
        public static Mesh EnsureStoneArchwayMesh()
        {
            string path = $"{Folder}/Mesh_StoneGateArch.asset";
            Mesh mesh = LoadOrCreateMesh(path, "Mesh_StoneGateArch");

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            const int archSegs = 12;
            const float innerR = 0.36f;
            const float springY = 0.45f;
            const float halfD = 0.5f;

            // 左右门柱实体
            AddBoxSubMesh(verts, uvs, tris, new Vector3(-0.43f, 0.5f, 0f), new Vector3(0.14f, 1.0f, 1.0f));
            AddBoxSubMesh(verts, uvs, tris, new Vector3(0.43f, 0.5f, 0f), new Vector3(0.14f, 1.0f, 1.0f));

            // 沿半圆拱券生成一圈楔形石拱块（Voussoirs）+ 顶部墙肩
            for (int i = 0; i < archSegs; i++)
            {
                float a0 = Mathf.Lerp(Mathf.PI, 0f, i / (float)archSegs);
                float a1 = Mathf.Lerp(Mathf.PI, 0f, (i + 1) / (float)archSegs);

                Vector2 in0 = new Vector2(Mathf.Cos(a0) * innerR, springY + Mathf.Sin(a0) * innerR);
                Vector2 in1 = new Vector2(Mathf.Cos(a1) * innerR, springY + Mathf.Sin(a1) * innerR);
                Vector2 out0 = new Vector2(in0.x, 1.0f);
                Vector2 out1 = new Vector2(in1.x, 1.0f);

                // 前面、背面、拱洞内底面与顶面
                AddQuad(verts, uvs, tris, new Vector3(in0.x, in0.y, -halfD), new Vector3(out0.x, out0.y, -halfD), new Vector3(out1.x, out1.y, -halfD), new Vector3(in1.x, in1.y, -halfD));
                AddQuad(verts, uvs, tris, new Vector3(in1.x, in1.y, halfD), new Vector3(out1.x, out1.y, halfD), new Vector3(out0.x, out0.y, halfD), new Vector3(in0.x, in0.y, halfD));
                AddQuad(verts, uvs, tris, new Vector3(in0.x, in0.y, halfD), new Vector3(in0.x, in0.y, -halfD), new Vector3(in1.x, in1.y, -halfD), new Vector3(in1.x, in1.y, halfD));
                AddQuad(verts, uvs, tris, new Vector3(out0.x, out0.y, -halfD), new Vector3(out0.x, out0.y, halfD), new Vector3(out1.x, out1.y, halfD), new Vector3(out1.x, out1.y, -halfD));
            }

            FinalizeMesh(mesh, verts, uvs, tris);
            return mesh;
        }

        private static void BuildLatheMesh(Mesh mesh, float[] ringY, float[] ringR, int sides)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            int rings = ringY.Length;
            for (int r = 0; r < rings; r++)
            {
                float v = r / (float)(rings - 1);
                for (int s = 0; s <= sides; s++)
                {
                    float u = s / (float)sides;
                    float a = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * ringR[r], ringY[r], Mathf.Sin(a) * ringR[r]));
                    uvs.Add(new Vector2(u * 2f, v * 2f));
                }
            }

            int stride = sides + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int bl = r * stride + s;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;
                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            }

            FinalizeMesh(mesh, verts, uvs, tris);
        }

        private static void StitchEdge(List<int> tris, int topStart, int botStart, int step, int count, bool flip)
        {
            for (int i = 0; i < count - 1; i++)
            {
                int t0 = topStart + i * step;
                int t1 = t0 + step;
                int b0 = botStart + i * step;
                int b1 = b0 + step;
                if (!flip)
                {
                    tris.Add(b0); tris.Add(t0); tris.Add(t1);
                    tris.Add(b0); tris.Add(t1); tris.Add(b1);
                }
                else
                {
                    tris.Add(b0); tris.Add(t1); tris.Add(t0);
                    tris.Add(b0); tris.Add(b1); tris.Add(t1);
                }
            }
        }

        private static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = verts.Count;
            verts.Add(a); uvs.Add(new Vector2(0, 0));
            verts.Add(b); uvs.Add(new Vector2(0, 1));
            verts.Add(c); uvs.Add(new Vector2(1, 1));
            verts.Add(d); uvs.Add(new Vector2(1, 0));
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        private static void AddBoxSubMesh(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 p000 = center + new Vector3(-h.x, -h.y, -h.z);
            Vector3 p100 = center + new Vector3(h.x, -h.y, -h.z);
            Vector3 p010 = center + new Vector3(-h.x, h.y, -h.z);
            Vector3 p110 = center + new Vector3(h.x, h.y, -h.z);
            Vector3 p001 = center + new Vector3(-h.x, -h.y, h.z);
            Vector3 p101 = center + new Vector3(h.x, -h.y, h.z);
            Vector3 p011 = center + new Vector3(-h.x, h.y, h.z);
            Vector3 p111 = center + new Vector3(h.x, h.y, h.z);

            AddQuad(verts, uvs, tris, p000, p010, p110, p100); // Front
            AddQuad(verts, uvs, tris, p101, p111, p011, p001); // Back
            AddQuad(verts, uvs, tris, p001, p011, p010, p000); // Left
            AddQuad(verts, uvs, tris, p100, p110, p111, p101); // Right
            AddQuad(verts, uvs, tris, p010, p011, p111, p110); // Top
            AddQuad(verts, uvs, tris, p001, p000, p100, p101); // Bottom
        }

        private static Mesh LoadOrCreateMesh(string assetPath, string name)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, assetPath);
            }
            return mesh;
        }

        private static void FinalizeMesh(Mesh mesh, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
        {
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }
    }
}
