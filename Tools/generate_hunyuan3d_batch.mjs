/**
 * 《朔雪孤关 / Frontier Bastion》腾讯云混元生3D 批量出模脚本 (Node.js 22 原生 fetch，零外部依赖)
 * 用法：
 *   $env:HUNYUAN3D_API_KEY="sk-..."
 *   node Tools/generate_hunyuan3d_batch.mjs --only Hero_MountedGeneral
 */

import fs from "node:fs";
import path from "node:path";
import { execSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const BASE_URL = "https://api.ai3d.cloud.tencent.com/v1/ai3d";
const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(__dirname, "..");
const OUT_DIR = path.join(REPO_ROOT, "ArtRaw", "Hunyuan3D");

const BATCH1_ASSETS = [
  {
    name: "Hero_MountedGeneral",
    prompt:
      "中国宋代边军重甲骑马大将，身披明光铠与暗红战袍，骑乘披甲战马，手持长柄陌刀，威严写实低多边形策略游戏模型，整体居中无底座，PBR材质",
  },
  {
    name: "Soldier_Modao",
    prompt:
      "中国宋代重甲步兵，铁扎甲与玄铁圆盾，手持长柄陌刀，风格化写实低多边形策略游戏角色，直立正面朝前，无底座，PBR材质",
  },
  {
    name: "Soldier_Crossbow",
    prompt:
      "中国宋代青甲弩兵，戴铁盔披披风，双手端持宋代神臂强弩瞄准前方，风格化写实低多边形策略游戏兵种，直立无底座，PBR材质",
  },
  {
    name: "Enemy_NorthernCavalry",
    prompt:
      "古代北方游牧重甲铁骑兵，皮毛暗红战甲与尖顶铁盔，骑乘黑马手持弯刀长矛，风格化写实低多边形游戏单位，正面朝前无底座，PBR材质",
  },
  {
    name: "Building_SongGatehouse",
    prompt:
      "中国北宋边塞青砖关隘主城楼，厚重青石城台，双层暗红琉璃瓦飞檐歇山顶，屋顶覆有薄雪，中式古建筑策略游戏模型，无底板，PBR材质",
  },
  {
    name: "Env_SnowPine",
    prompt:
      "北方严寒高山针叶雪松树，深绿松针上覆盖厚重白雪，粗壮暗褐树干，风格化写实低多边形游戏树木资产，无地面底座，PBR材质",
  },
];

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function postJson(apiKey, route, payload) {
  const res = await fetch(`${BASE_URL}/${route}`, {
    method: "POST",
    headers: {
      Authorization: `Bearer ${apiKey}`,
      "Content-Type": "application/json; charset=utf-8",
    },
    body: JSON.stringify(payload),
  });

  const text = await res.text();
  if (!res.ok) {
    throw new Error(`HTTP ${res.status} on /${route}: ${text}`);
  }

  const data = JSON.parse(text);
  const response = data.Response ?? data;
  if (response && response.Error) {
    throw new Error(`API Error [${response.Error.Code}]: ${response.Error.Message}`);
  }
  return response;
}

async function downloadAndSave(url, baseName, fileType) {
  fs.mkdirSync(OUT_DIR, { recursive: true });
  const res = await fetch(url);
  if (!res.ok) {
    throw new Error(`Download failed HTTP ${res.status}: ${url}`);
  }
  const buf = Buffer.from(await res.arrayBuffer());

  // 检测 ZIP 魔数 PK\x03\x04
  const isZip = buf.length >= 4 && buf[0] === 0x50 && buf[1] === 0x4b && buf[2] === 0x03 && buf[3] === 0x04;
  if (isZip) {
    const tmpZip = path.join(OUT_DIR, `${baseName}_tmp.zip`);
    const extractDir = path.join(OUT_DIR, baseName);
    fs.mkdirSync(extractDir, { recursive: true });
    fs.writeFileSync(tmpZip, buf);
    execSync(
      `powershell -NoProfile -Command "Expand-Archive -Path '${tmpZip}' -DestinationPath '${extractDir}' -Force"`,
      { stdio: "inherit" }
    );
    fs.unlinkSync(tmpZip);

    // 递归查找解压出的模型文件并按标准前缀重命名
    const findModels = (dir) => {
      let found = [];
      for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
        const full = path.join(dir, entry.name);
        if (entry.isDirectory()) found = found.concat(findModels(full));
        else if (/\.(fbx|obj|glb)$/i.test(entry.name)) found.push(full);
      }
      return found;
    };

    const models = findModels(extractDir);
    if (models.length > 0) {
      const ext = path.extname(models[0]).toLowerCase();
      const target = path.join(extractDir, `${baseName}${ext}`);
      if (models[0] !== target) {
        fs.renameSync(models[0], target);
      }
      return target;
    }
    return extractDir;
  }

  const ext = `.${String(fileType || "fbx").toLowerCase()}`;
  const outPath = path.join(OUT_DIR, `${baseName}${ext}`);
  fs.writeFileSync(outPath, buf);
  return outPath;
}

async function main() {
  const apiKey = (process.env.HUNYUAN3D_API_KEY || "").trim();
  if (!apiKey) {
    console.error("错误：请设置环境变量 HUNYUAN3D_API_KEY");
    process.exit(1);
  }

  const args = process.argv.slice(2);
  let format = "FBX";
  const onlySet = new Set();

  for (let i = 0; i < args.length; i++) {
    if (args[i] === "--format" && args[i + 1]) {
      format = args[++i].toUpperCase();
    } else if (args[i] === "--only") {
      while (args[i + 1] && !args[i + 1].startsWith("--")) {
        onlySet.add(args[++i]);
      }
    }
  }

  const targets = onlySet.size > 0
    ? BATCH1_ASSETS.filter((a) => onlySet.has(a.name))
    : BATCH1_ASSETS;

  const pending = new Map();
  for (const item of targets) {
    try {
      console.log(`[提交] ${item.name} (ResultFormat=${format}, EnablePBR=true) ...`);
      const resp = await postJson(apiKey, "submit", {
        Prompt: item.prompt,
        ResultFormat: format,
        EnablePBR: true,
        FaceCount: 40000,
      });
      const jobId = resp.JobId || resp.id;
      if (!jobId) throw new Error(`未返回 JobId: ${JSON.stringify(resp)}`);
      console.log(`  -> JobId: ${jobId}`);
      pending.set(item.name, jobId);
      await sleep(1000);
    } catch (err) {
      console.error(`[提交失败] ${item.name}: ${err.message}`);
    }
  }

  if (pending.size === 0) process.exit(1);

  const start = Date.now();
  const saved = [];
  while (pending.size > 0 && Date.now() - start < 480_000) {
    await sleep(6000);
    const elapsed = Math.floor((Date.now() - start) / 1000);
    for (const [name, jobId] of Array.from(pending.entries())) {
      try {
        const q = await postJson(apiKey, "query", { JobId: jobId });
        const status = String(q.Status || q.status || "UNKNOWN").toUpperCase();
        if (status === "DONE" || status === "COMPLETED" || status === "SUCCESS") {
          const files = q.ResultFile3Ds || q.data || [];
          if (files.length === 0) throw new Error(`无输出文件: ${JSON.stringify(q)}`);
          const chosen = files.find((f) => String(f.Type || "").toUpperCase() === format) || files[0];
          const url = chosen.Url || chosen.url;
          const fileType = chosen.Type || format;
          const savedPath = await downloadAndSave(url, name, fileType);
          console.log(`[完成 ${elapsed}s] ${name} -> ${savedPath} (type=${fileType})`);
          saved.push(savedPath);
          pending.delete(name);
        } else if (status === "FAIL" || status === "FAILED") {
          console.error(`[失败 ${elapsed}s] ${name}: ${q.ErrorMessage || q.ErrorCode || JSON.stringify(q)}`);
          pending.delete(name);
        } else {
          console.log(`  ... [${elapsed}s] ${name}: ${status}`);
        }
      } catch (err) {
        console.error(`[查询异常 ${elapsed}s] ${name}: ${err.message}`);
      }
    }
  }

  console.log(`\n共成功下载 ${saved.length} 个混元3D精模至 ${OUT_DIR}`);
  process.exit(saved.length > 0 ? 0 : 1);
}

main();
