using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FrontierBastion.Editor
{
    /// <summary>
    /// 写实多层垂枝覆雪松树、细分飘动燕尾战旗、360°立体跳动火焰与河岸岩石网格生成器：
    /// 彻底消灭“几何圆锥松树”“硬方块战旗”“大黄球烽火”等原型占位感！
    /// </summary>
    public static class ProceduralPineMeshBuilder
    {
        private const string Folder = ProceduralFrontierArtBuilder.GeneratedArtFolder;

        /// <summary>
        /// 生成带根部外扩的虬曲真实松树干网格（高度 0 ~ 8.6m）。
        /// </summary>
        public static Mesh EnsureOrganicPineTrunkMesh()
        {
            string path = $"{Folder}/Mesh_PineTrunk_Organic.asset";
            Mesh mesh = LoadOrCreateMesh(path, "Mesh_PineTrunk_Organic");

            const int rings = 10;
            const int sides = 9;
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float y = t * 8.6f;
                // 底部树根自然外扩，向上逐渐收细并略带自然弯曲
                float flare = r == 0 ? 1.48f : (r == 1 ? 1.15f : 1.0f);
                float radius = Mathf.Lerp(0.36f, 0.045f, Mathf.Pow(t, 0.85f)) * flare;
                float bendX = Mathf.Sin(t * Mathf.PI * 1.4f) * 0.14f * t;
                float bendZ = Mathf.Cos(t * Mathf.PI * 1.1f) * 0.09f * t;

                for (int s = 0; s <= sides; s++)
                {
                    float a = (s / (float)sides) * Mathf.PI * 2f;
                    float gnarl = 1f + Mathf.Sin(a * 3f + t * 8f) * 0.08f;
                    verts.Add(new Vector3(
                        bendX + Mathf.Cos(a) * radius * gnarl,
                        y,
                        bendZ + Mathf.Sin(a) * radius * gnarl));
                    uvs.Add(new Vector2(s / (float)sides * 2f, t * 5f));
                }
            }

            int stride = sides + 1;
            for (int r = 0; r < rings; r++)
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
            return mesh;
        }

        /// <summary>
        /// 生成 48 簇自然螺旋排布的多层垂枝针叶冠网格：
        /// 每根枝桠向外伸展后受积雪重压微垂，顶面法线朝上由 SongYuanStylizedLit 自动覆雪，底面保持苍翠深绿！
        /// </summary>
        public static Mesh EnsureLayeredSnowPineFoliageMesh()
        {
            string path = $"{Folder}/Mesh_PineFoliage_Layered.asset";
            Mesh mesh = LoadOrCreateMesh(path, "Mesh_PineFoliage_Layered");

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            System.Random rng = new System.Random(2026);
            const int branchCount = 66;
            const float goldenAngle = 2.3999632f;

            for (int b = 0; b < branchCount; b++)
            {
                float t = b / (float)(branchCount - 1); // 0=底层宽枝 -> 1=树梢尖枝
                float baseY = Mathf.Lerp(1.55f, 8.65f, t);
                float angle = b * goldenAngle + (float)(rng.NextDouble() - 0.5) * 0.25f;
                float length = Mathf.Lerp(2.15f, 0.38f, Mathf.Pow(t, 0.90f)) * (0.86f + (float)rng.NextDouble() * 0.26f);
                float width = length * Mathf.Lerp(0.38f, 0.52f, t);
                float droop = Mathf.Lerp(-0.56f, 0.16f, t); // 下层厚雪压枝微垂，顶梢微昂
                float thickness = Mathf.Lerp(0.22f, 0.10f, t);

                AddDroopingBough(verts, uvs, tris, baseY, angle, length, width, droop, thickness);
                // 两侧各添一根细小分叉针叶侧枝，近景彻底告别大片几何面感！
                if (t < 0.78f)
                {
                    AddDroopingBough(verts, uvs, tris, baseY - 0.08f, angle + 0.36f, length * 0.74f, width * 0.62f, droop * 0.85f, thickness * 0.72f);
                    AddDroopingBough(verts, uvs, tris, baseY - 0.08f, angle - 0.36f, length * 0.74f, width * 0.62f, droop * 0.85f, thickness * 0.72f);
                }
            }

            // 顶部树梢小枝簇，收出尖锐挺拔的寒带雪松轮廓
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + 0.35f;
                AddDroopingBough(verts, uvs, tris, 8.65f, a, 0.45f, 0.32f, 0.55f, 0.12f);
            }

            FinalizeMesh(mesh, verts, uvs, tris);
            return mesh;
        }

        private static void AddDroopingBough(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            float baseY,
            float yawRad,
            float length,
            float halfWidth,
            float droopY,
            float thickness)
        {
            Vector3 fwd = new Vector3(Mathf.Cos(yawRad), 0f, Mathf.Sin(yawRad));
            Vector3 right = new Vector3(-fwd.z, 0f, fwd.x);

            // 构造一根带 3 节自然拱弯 + 锯齿针叶边缘的立体枝叶簇（顶部隆起接雪，底部有厚度）
            Vector3 root = new Vector3(0f, baseY, 0f) + fwd * 0.10f;
            Vector3 mid1 = root + fwd * (length * 0.42f) + Vector3.up * (droopY * 0.28f);
            Vector3 mid2 = root + fwd * (length * 0.76f) + Vector3.up * (droopY * 0.70f);
            Vector3 tip = root + fwd * length + Vector3.up * droopY;

            Vector3 m1L = mid1 - right * (halfWidth * 0.85f) - Vector3.up * (thickness * 0.35f);
            Vector3 m1R = mid1 + right * (halfWidth * 0.85f) - Vector3.up * (thickness * 0.35f);
            Vector3 m1Top = mid1 + Vector3.up * thickness;
            Vector3 m1Bot = mid1 - Vector3.up * (thickness * 0.55f);

            Vector3 m2L = mid2 - right * (halfWidth * 0.56f) - Vector3.up * (thickness * 0.28f);
            Vector3 m2R = mid2 + right * (halfWidth * 0.56f) - Vector3.up * (thickness * 0.28f);
            Vector3 m2Top = mid2 + Vector3.up * (thickness * 0.72f);
            Vector3 m2Bot = mid2 - Vector3.up * (thickness * 0.42f);

            int baseIdx = verts.Count;
            verts.Add(root);  uvs.Add(new Vector2(0.5f, 0.0f)); // 0
            verts.Add(m1L);   uvs.Add(new Vector2(0.0f, 0.4f)); // 1
            verts.Add(m1Top); uvs.Add(new Vector2(0.5f, 0.4f)); // 2
            verts.Add(m1R);   uvs.Add(new Vector2(1.0f, 0.4f)); // 3
            verts.Add(m1Bot); uvs.Add(new Vector2(0.5f, 0.4f)); // 4
            verts.Add(m2L);   uvs.Add(new Vector2(0.15f, 0.75f)); // 5
            verts.Add(m2Top); uvs.Add(new Vector2(0.5f, 0.75f)); // 6
            verts.Add(m2R);   uvs.Add(new Vector2(0.85f, 0.75f)); // 7
            verts.Add(m2Bot); uvs.Add(new Vector2(0.5f, 0.75f)); // 8
            verts.Add(tip);   uvs.Add(new Vector2(0.5f, 1.0f)); // 9

            void Tri(int a, int b, int c)
            {
                tris.Add(baseIdx + a);
                tris.Add(baseIdx + b);
                tris.Add(baseIdx + c);
            }

            // 顶面覆雪针叶（法线朝上）
            Tri(0, 1, 2); Tri(0, 2, 3);
            Tri(1, 5, 6); Tri(1, 6, 2);
            Tri(2, 6, 7); Tri(2, 7, 3);
            Tri(5, 9, 6); Tri(6, 9, 7);

            // 底面苍翠松针（法线朝下，形成厚重阴影面）
            Tri(0, 4, 1); Tri(0, 3, 4);
            Tri(1, 4, 8); Tri(1, 8, 5);
            Tri(4, 3, 7); Tri(4, 7, 8);
            Tri(5, 8, 9); Tri(8, 7, 9);
        }

        /// <summary>
        /// 生成 14x6 细分燕尾飘带布料战旗网格（uv.x=0 锚定旗杆，uv.x=1 迎风飘荡，适配 WindClothBanner.shader）。
        /// </summary>
        public static Mesh EnsureSubdividedBannerClothMesh()
        {
            string path = $"{Folder}/Mesh_WindBannerCloth.asset";
            Mesh mesh = LoadOrCreateMesh(path, "Mesh_WindBannerCloth");

            const int segX = 14;
            const int segY = 6;
            const float width = 1.65f;
            const float height = 1.05f;

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            for (int y = 0; y <= segY; y++)
            {
                float v = y / (float)segY;
                float py = (v - 0.5f) * height;
                for (int x = 0; x <= segX; x++)
                {
                    float u = x / (float)segX;
                    // 尾部向内轻微收出宋式燕尾缺口感
                    float notch = u > 0.85f ? (1f - Mathf.Abs(v - 0.5f) * 2f) * 0.22f * ((u - 0.85f) / 0.15f) : 0f;
                    float pz = -(u - notch) * width;
                    verts.Add(new Vector3(0f, py, pz));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = segX + 1;
            for (int y = 0; y < segY; y++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int bl = y * stride + x;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;
                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            }

            FinalizeMesh(mesh, verts, uvs, tris);
            return mesh;
        }

        /// <summary>
        /// 生成 3 片交叉立体火舌网格（适配 StylizedBeaconFire.shader，彻底消灭难看的大黄球！）。
        /// </summary>
        public static Mesh EnsureVolumetricFlameMesh()
        {
            string path = $"{Folder}/Mesh_VolumetricFlame.asset";
            Mesh mesh = LoadOrCreateMesh(path, "Mesh_VolumetricFlame");

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            const int planes = 3;
            const int heightSegs = 6;

            for (int p = 0; p < planes; p++)
            {
                float angle = (p / (float)planes) * Mathf.PI;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                int baseIdx = verts.Count;

                for (int h = 0; h <= heightSegs; h++)
                {
                    float v = h / (float)heightSegs;
                    float y = v * 2.8f;
                    float halfW = Mathf.Lerp(1.15f, 0.32f, v * v);
                    verts.Add(-dir * halfW + Vector3.up * y);
                    uvs.Add(new Vector2(0f, v));
                    verts.Add(dir * halfW + Vector3.up * y);
                    uvs.Add(new Vector2(1f, v));
                }

                for (int h = 0; h < heightSegs; h++)
                {
                    int bl = baseIdx + h * 2;
                    int br = bl + 1;
                    int tl = bl + 2;
                    int tr = bl + 3;
                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            }

            FinalizeMesh(mesh, verts, uvs, tris);
            return mesh;
        }

        /// <summary>
        /// 生成自然多面体雪山河岸巨石网格（取代规整的方块石头）。
        /// </summary>
        public static Mesh EnsureBoulderMesh()
        {
            string path = $"{Folder}/Mesh_AlpineBoulder.asset";
            Mesh mesh = LoadOrCreateMesh(path, "Mesh_AlpineBoulder");

            // 基于低细分球体加多层 3D 噪波压扁成天然风化花岗岩巨石
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh src = temp.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] srcVerts = src.vertices;
            Vector2[] srcUvs = src.uv;
            int[] srcTris = src.triangles;
            Object.DestroyImmediate(temp);

            List<Vector3> verts = new List<Vector3>(srcVerts.Length);
            for (int i = 0; i < srcVerts.Length; i++)
            {
                Vector3 v = srcVerts[i];
                float n = Mathf.PerlinNoise(v.x * 2.4f + 5.1f, v.z * 2.4f + 3.7f) * 0.38f
                        + Mathf.PerlinNoise(v.y * 3.1f + 1.2f, v.x * 3.1f + 7.4f) * 0.22f;
                v.x *= 1.15f + n * 0.45f;
                v.y *= (v.y < 0f ? 0.55f : 0.82f) + n * 0.25f;
                v.z *= 1.05f + n * 0.40f;
                verts.Add(v);
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, srcUvs);
            mesh.SetTriangles(srcTris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// 程序绘制 512x512 宋元边塞锦缎牙旗贴图（深底丝绸织纹 + 鎏金双边框 + 菱纹兵符徽记）。
        /// </summary>
        public static Texture2D EnsureSongBannerTexture(string fileName, Color primaryColor, Color goldAccent)
        {
            string assetPath = $"{Folder}/{fileName}";
            string fullPath = System.IO.Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));

            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    // 丝绸织布细腻斜纹 + 边缘做旧暗影
                    float weave = (Mathf.Sin((x + y) * 1.6f) * 0.035f) + (Mathf.PerlinNoise(u * 14f, v * 14f) - 0.5f) * 0.08f;
                    Color c = primaryColor + new Color(weave, weave, weave, 0f);

                    // 宋军牙旗鎏金外框与内框
                    bool outerBorder = u < 0.06f || u > 0.94f || v < 0.08f || v > 0.92f;
                    bool innerLine = (Mathf.Abs(u - 0.11f) < 0.015f || Mathf.Abs(u - 0.89f) < 0.015f ||
                                      Mathf.Abs(v - 0.14f) < 0.018f || Mathf.Abs(v - 0.86f) < 0.018f)
                                     && u > 0.10f && u < 0.90f && v > 0.13f && v < 0.87f;

                    // 旗心金色菱形战徽 + 宋式方胜纹
                    float dx = Mathf.Abs(u - 0.48f);
                    float dy = Mathf.Abs(v - 0.50f);
                    float diamond = dx * 1.45f + dy * 1.15f;
                    bool emblemRing = diamond > 0.20f && diamond < 0.25f;
                    bool emblemCore = diamond < 0.11f && (Mathf.Abs(dx - dy) < 0.035f || dx < 0.025f || dy < 0.025f);

                    if (outerBorder) c = Color.Lerp(primaryColor * 0.55f, goldAccent, 0.72f);
                    else if (innerLine || emblemRing || emblemCore) c = goldAccent;

                    // 靠旗尾轻微烟熏做旧，更有百战老兵质感
                    c *= Mathf.Lerp(1.0f, 0.82f, u * u);
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            System.IO.File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                ti.anisoLevel = 16;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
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
