#!/usr/bin/env python3
"""
《朔雪孤关 / Frontier Bastion》腾讯云混元生3D OpenAI 兼容接口批量出模脚本。
Endpoint:
  POST https://api.ai3d.cloud.tencent.com/v1/ai3d/submit
  POST https://api.ai3d.cloud.tencent.com/v1/ai3d/query

环境变量：
  HUNYUAN3D_API_KEY   在腾讯云混元控制台创建的 sk-... API Key（绝不硬编码进源码）
"""

import argparse
import json
import os
import sys
import time
import urllib.error
import urllib.request
import zipfile
from pathlib import Path

BASE_URL = "https://api.ai3d.cloud.tencent.com/v1/ai3d"

BATCH1_ASSETS = [
    (
        "Hero_MountedGeneral",
        "中国宋代边军重甲骑马大将，身披明光铠与暗红战袍，骑乘披甲战马，手持长柄陌刀，威严写实低多边形策略游戏模型，整体居中无底座，PBR材质",
    ),
    (
        "Soldier_Modao",
        "中国宋代重甲步兵，铁扎甲与玄铁圆盾，手持长柄陌刀，风格化写实低多边形策略游戏角色，直立正面朝前，无底座，PBR材质",
    ),
    (
        "Soldier_Crossbow",
        "中国宋代青甲弩兵，戴铁盔披披风，双手端持宋代神臂强弩瞄准前方，风格化写实低多边形策略游戏兵种，直立无底座，PBR材质",
    ),
    (
        "Enemy_NorthernCavalry",
        "古代北方游牧重甲铁骑兵，皮毛暗红战甲与尖顶铁盔，骑乘黑马手持弯刀长矛，风格化写实低多边形游戏单位，正面朝前无底座，PBR材质",
    ),
    (
        "Building_SongGatehouse",
        "中国北宋边塞青砖关隘主城楼，厚重青石城台，双层暗红琉璃瓦飞檐歇山顶，屋顶覆有薄雪，中式古建筑策略游戏模型，无底板，PBR材质",
    ),
    (
        "Env_SnowPine",
        "北方严寒高山针叶雪松树，深绿松针上覆盖厚重白雪，粗壮暗褐树干，风格化写实低多边形游戏树木资产，无地面底座，PBR材质",
    ),
]


def post_json(api_key: str, path: str, payload: dict) -> dict:
    body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
    req = urllib.request.Request(
        f"{BASE_URL}/{path}",
        data=body,
        method="POST",
        headers={
            "Authorization": f"Bearer {api_key}",
            "Content-Type": "application/json; charset=utf-8",
        },
    )
    try:
        with urllib.request.urlopen(req, timeout=30) as resp:
            raw = resp.read().decode("utf-8")
            data = json.loads(raw)
    except urllib.error.HTTPError as e:
        err_body = e.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"HTTP {e.code} on /{path}: {err_body}") from e

    response = data.get("Response", data)
    if isinstance(response, dict) and "Error" in response:
        err = response["Error"]
        raise RuntimeError(f"API Error [{err.get('Code')}]: {err.get('Message')}")
    return response


def download_and_extract(url: str, target_dir: Path, base_name: str, fmt: str) -> Path:
    target_dir.mkdir(parents=True, exist_ok=True)
    tmp_path = target_dir / f"{base_name}_download.tmp"
    urllib.request.urlretrieve(url, tmp_path)

    if zipfile.is_zipfile(tmp_path):
        extract_sub = target_dir / base_name
        extract_sub.mkdir(parents=True, exist_ok=True)
        with zipfile.ZipFile(tmp_path, "r") as zf:
            zf.extractall(extract_sub)
        tmp_path.unlink(missing_ok=True)

        for ext in (".fbx", ".obj", ".glb"):
            matches = list(extract_sub.rglob(f"*{ext}"))
            if matches:
                final_model = extract_sub / f"{base_name}{ext}"
                if matches[0] != final_model:
                    matches[0].replace(final_model)
                return final_model
        return extract_sub

    ext = f".{fmt.lower()}"
    final_path = target_dir / f"{base_name}{ext}"
    tmp_path.replace(final_path)
    return final_path


def submit_job(api_key: str, name: str, prompt: str, fmt: str) -> str:
    payload = {
        "Prompt": prompt,
        "ResultFormat": fmt.upper(),
        "EnablePBR": True,
    }
    print(f"[提交] {name} (ResultFormat={fmt.upper()}, EnablePBR=True) ...", flush=True)
    resp = post_json(api_key, "submit", payload)
    job_id = resp.get("JobId") or resp.get("id")
    if not job_id:
        raise RuntimeError(f"提交 {name} 未返回 JobId: {resp}")
    print(f"  -> JobId: {job_id}", flush=True)
    return job_id


def poll_jobs(api_key: str, jobs: list, fmt: str, out_dir: Path, max_wait_sec: int = 420) -> list:
    pending = dict(jobs)  # name -> job_id
    saved_paths = []
    start = time.time()

    while pending and (time.time() - start) < max_wait_sec:
        time.sleep(6)
        elapsed = int(time.time() - start)
        for name in list(pending.keys()):
            job_id = pending[name]
            q_resp = post_json(api_key, "query", {"JobId": job_id})
            status = str(q_resp.get("Status") or q_resp.get("status") or "UNKNOWN").upper()
            if status in ("DONE", "COMPLETED", "SUCCESS"):
                files = q_resp.get("ResultFile3Ds") or q_resp.get("data") or []
                if not files:
                    raise RuntimeError(f"{name} 完成但 ResultFile3Ds 为空: {q_resp}")
                chosen = files[0]
                for f in files:
                    if str(f.get("Type", "")).upper() == fmt.upper():
                        chosen = f
                        break
                url = chosen.get("Url") or chosen.get("url")
                file_type = chosen.get("Type") or fmt
                saved = download_and_extract(url, out_dir, name, file_type)
                print(f"[完成 {elapsed}s] {name} -> {saved} (type={file_type})", flush=True)
                saved_paths.append(saved)
                del pending[name]
            elif status in ("FAIL", "FAILED"):
                err_msg = q_resp.get("ErrorMessage") or q_resp.get("ErrorCode") or str(q_resp)
                print(f"[失败 {elapsed}s] {name}: {err_msg}", file=sys.stderr, flush=True)
                del pending[name]
            else:
                print(f"  ... [{elapsed}s] {name}: {status}", flush=True)

    if pending:
        print(f"[超时] 仍有未完成任务: {pending}", file=sys.stderr, flush=True)
    return saved_paths


def main() -> int:
    parser = argparse.ArgumentParser(description="批量调用腾讯云混元生3D OpenAI兼容接口生成首批游戏精模")
    parser.add_argument("--format", choices=["FBX", "OBJ", "GLB"], default="FBX")
    parser.add_argument("--only", nargs="*", help="仅生成指定模型前缀")
    args = parser.parse_args()

    api_key = os.environ.get("HUNYUAN3D_API_KEY", "").strip()
    if not api_key:
        print("错误：请先设置环境变量 HUNYUAN3D_API_KEY", file=sys.stderr)
        return 1

    repo_root = Path(__file__).resolve().parent.parent
    out_dir = repo_root / "ArtRaw" / "Hunyuan3D"
    out_dir.mkdir(parents=True, exist_ok=True)

    targets = BATCH1_ASSETS
    if args.only:
        wanted = set(args.only)
        targets = [item for item in BATCH1_ASSETS if item[0] in wanted]

    submitted = []
    for name, prompt in targets:
        try:
            job_id = submit_job(api_key, name, prompt, args.format)
            submitted.append((name, job_id))
            time.sleep(1.0)
        except Exception as ex:
            print(f"[提交失败] {name}: {ex}", file=sys.stderr, flush=True)

    if not submitted:
        return 1

    saved = poll_jobs(api_key, submitted, args.format, out_dir)
    print(f"\n成功下载 {len(saved)} / {len(submitted)} 个混元3D精模至 {out_dir}", flush=True)
    return 0 if saved else 1


if __name__ == "__main__":
    raise SystemExit(main())
