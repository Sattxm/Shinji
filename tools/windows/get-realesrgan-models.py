#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-2.0-or-later
"""Fetches Real-ESRGAN's ncnn models (BSD-3-Clause) for Shinji's bundle.

Source: realesrgan-ncnn-py 2.0.0 on PyPI (BSD-3-Clause), which carries the official model files of
xinntao/Real-ESRGAN-ncnn-vulkan. The wheel is located through PyPI's JSON API and checked against PyPI's SHA-256; every
model file is then checked against tools/windows/realesrgan-models.sha256. Nothing from the wheel is executed: only the
.param/.bin data files are extracted. Usage: get-realesrgan-models.py <out-dir>
"""
import hashlib, json, os, sys, urllib.request, zipfile, io

PACKAGE, VERSION, WHEEL_TAG = "realesrgan-ncnn-py", "2.0.0", "cp312-none-win_amd64.whl"
here = os.path.dirname(os.path.abspath(__file__))
out = sys.argv[1]
os.makedirs(out, exist_ok=True)
pinned = {}
for line in open(os.path.join(here, "realesrgan-models.sha256")):
    digest, name = line.split()
    pinned[name] = digest

meta = json.load(urllib.request.urlopen(f"https://pypi.org/pypi/{PACKAGE}/{VERSION}/json", timeout=60))
wheel = next(u for u in meta["urls"] if u["filename"].endswith(WHEEL_TAG))
data = urllib.request.urlopen(wheel["url"], timeout=300).read()
if hashlib.sha256(data).hexdigest() != wheel["digests"]["sha256"]:
    sys.exit(f"{wheel['filename']}: does not match PyPI's SHA-256")
with zipfile.ZipFile(io.BytesIO(data)) as z:
    for name, digest in pinned.items():
        blob = z.read(f"realesrgan_ncnn_py/models/{name}")
        if hashlib.sha256(blob).hexdigest() != digest:
            sys.exit(f"{name}: SHA-256 differs from the pinned value")
        open(os.path.join(out, name), "wb").write(blob)
print(f"{len(pinned)} Real-ESRGAN model files verified into {out} (from {wheel['filename']})")
