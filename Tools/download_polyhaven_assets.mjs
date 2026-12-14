/**
 * 《朔雪孤关 / Frontier Bastion》一键拉取 PolyHaven CC0 免费自然 3D 扫描模型、2K PBR 贴图与 4K PureSky HDRI 天空盒
 * 用法：node Tools/download_polyhaven_assets.mjs
 * 说明：这些公共 CC0 资源（含 237MB 原始冷杉扫描模）体积巨大，用本脚本在新电脑上一键直接从 PolyHaven CDN 下载，
 *       避免 Git 仓库膨胀或 LFS 流量超限。
 */
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(__dirname, "..");
const PBR_DIR = path.join(ROOT, "UnityProject", "Assets", "_Project", "GeneratedArt", "PBR");
const HDRI_DIR = path.join(ROOT, "UnityProject", "Assets", "_Project", "GeneratedArt", "HDRI");
const NATURE_DIR = path.join(ROOT, "UnityProject", "Assets", "_Project", "Models", "PolyHavenNature");

async function downloadFile(url, dest) {
  if (fs.existsSync(dest) && fs.statSync(dest).size > 1024) {
    console.log(`[SKIP] ${path.relative(ROOT, dest)}`);
    return;
  }
  fs.mkdirSync(path.dirname(dest), { recursive: true });
  const res = await fetch(url);
  if (!res.ok) throw new Error(`HTTP ${res.status} for ${url}`);
  const buf = Buffer.from(await res.arrayBuffer());
  fs.writeFileSync(dest, buf);
  console.log(`[OK]   ${path.relative(ROOT, dest)} (${(buf.length / 1024 / 1024).toFixed(2)} MB)`);
}

async function fetchAssetFiles(id) {
  const res = await fetch(`https://api.polyhaven.com/files/${id}`);
  if (!res.ok) throw new Error(`PolyHaven API ${res.status} for ${id}`);
  return await res.json();
}

async function downloadPbrTexture(assetId, prefix) {
  const files = await fetchAssetFiles(assetId);
  const diffUrl = files.Diffuse?.["2k"]?.jpg?.url || files.Diffuse?.["2k"]?.png?.url;
  const normUrl = files.nor_gl?.["2k"]?.jpg?.url || files.nor_gl?.["2k"]?.png?.url;
  if (diffUrl) await downloadFile(diffUrl, path.join(PBR_DIR, `${prefix}_Albedo.jpg`));
  if (normUrl) await downloadFile(normUrl, path.join(PBR_DIR, `${prefix}_Normal.jpg`));
}

async function downloadHdri(assetId, resKey, outName) {
  const files = await fetchAssetFiles(assetId);
  const url = files.hdri?.[resKey]?.hdr?.url || files.hdri?.["2k"]?.hdr?.url;
  if (url) await downloadFile(url, path.join(HDRI_DIR, outName));
}

async function downloadModel(assetId) {
  const files = await fetchAssetFiles(assetId);
  const fbxInfo = files.fbx?.["2k"]?.fbx;
  if (!fbxInfo) return;
  const baseDir = path.join(NATURE_DIR, assetId);
  await downloadFile(fbxInfo.url, path.join(baseDir, path.basename(fbxInfo.url)));
  if (fbxInfo.include) {
    for (const [relPath, meta] of Object.entries(fbxInfo.include)) {
      await downloadFile(meta.url, path.join(baseDir, relPath));
    }
  }
}

async function main() {
  console.log("=== 1/3 下载 2K CC0 PBR 地表与古建材质 ===");
  const pbrList = [
    ["snow_02", "Snow"],
    ["rock_face_03", "CliffRock"],
    ["stone_wall", "FortressBrick"],
    ["cobblestone_floor_01", "CourtyardStone"],
    ["bark_brown_02", "PineBark"],
    ["roof_07", "SongRoofTile"],
    ["wood_planks_dirt", "TimberWood"],
  ];
  for (const [id, prefix] of pbrList) {
    try { await downloadPbrTexture(id, prefix); } catch (e) { console.warn(`[WARN] ${id}: ${e.message}`); }
  }

  console.log("=== 2/3 下载 4K/2K PureSky 全景 HDRI 天空盒 ===");
  const hdriList = [
    ["kloofendal_48d_partly_cloudy_puresky", "2k", "Sky_Noon_2K.hdr"],
    ["qwantani_sunrise_puresky", "2k", "Sky_Dawn_2K.hdr"],
    ["kloofendal_43d_clear_puresky", "4k", "Sky_Sunset_4K.hdr"],
    ["rogland_clear_night", "2k", "Sky_Night_2K.hdr"],
  ];
  for (const [id, resKey, name] of hdriList) {
    try { await downloadHdri(id, resKey, name); } catch (e) { console.warn(`[WARN] ${id}: ${e.message}`); }
  }

  console.log("=== 3/3 下载 PolyHaven 真实扫描 3D 巨石与冷杉（可选跳过 237MB 冷杉请加 --no-fir） ===");
  await downloadModel("boulder_01");
  await downloadModel("rock_moss_set_01");
  if (!process.argv.includes("--no-fir")) {
    await downloadModel("fir_tree_01");
  }
  console.log("全部 PolyHaven CC0 资产同步完成！");
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
