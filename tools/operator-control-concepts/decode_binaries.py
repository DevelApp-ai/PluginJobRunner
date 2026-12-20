"""Restore and verify the raw binaries from their committed base64 text files.

Run from the repository root:
    python3 tools/operator-control-concepts/decode_binaries.py

No third-party packages are required. This does not import the file into Penpot.
"""
from __future__ import annotations

import base64
import hashlib
import io
import json
import sys
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO_ROOT = HERE.parent.parent
SOURCE = REPO_ROOT / "docs" / "operator-control-concepts"


def sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def decode(path: Path) -> bytes:
    compact = b"".join(path.read_bytes().split())
    return base64.b64decode(compact, validate=True)


def verify_zip(name: str, data: bytes) -> zipfile.ZipFile:
    archive = zipfile.ZipFile(io.BytesIO(data))
    bad = archive.testzip()
    if bad:
        raise RuntimeError(f"{name}: CRC failure in {bad}")
    return archive


def verify_checksums() -> int:
    checksum_path = SOURCE / "checksums.sha256"
    failures = []
    count = 0
    for line in checksum_path.read_text(encoding="ascii").splitlines():
        if not line.strip():
            continue
        expected, relative = line.split("  ", 1)
        path = Path(relative)
        if path.is_absolute() or ".." in path.parts:
            failures.append(f"Unsafe checksum path: {relative}")
            continue
        target = SOURCE / path
        if not target.is_file():
            failures.append(f"Missing: {relative}")
            continue
        actual = sha(target.read_bytes())
        if actual != expected:
            failures.append(f"Hash mismatch: {relative}: expected {expected}, got {actual}")
        count += 1
    if failures:
        raise RuntimeError("Checksum verification failed:\n" + "\n".join(failures))
    return count


def main() -> None:
    delivery = json.loads((SOURCE / "delivery-audit.json").read_text(encoding="utf-8"))
    archive_report = json.loads((SOURCE / "archive-audit.json").read_text(encoding="utf-8"))
    if delivery.get("status") != "PASS" or archive_report.get("status") != "PASS":
        raise RuntimeError("Delivery or archive audit is not PASS")
    expected = {
        delivery["nativeFile"]: delivery["nativeSha256"],
        delivery["packFile"]: delivery["packSha256"],
    }
    encoded_hashes = {row["path"]: row["sha256"] for row in delivery.get("base64Members", [])}
    decoded: dict[str, bytes] = {}
    for raw_name, expected_hash in expected.items():
        b64_path = SOURCE / (raw_name + ".base64")
        text_bytes = b64_path.read_bytes()
        if b64_path.name in encoded_hashes and sha(text_bytes) != encoded_hashes[b64_path.name]:
            raise RuntimeError(f"{b64_path.name}: base64 text hash does not match delivery-audit.json")
        data = decode(b64_path)
        actual_hash = sha(data)
        if actual_hash != expected_hash:
            raise RuntimeError(f"{b64_path.name}: decoded SHA-256 {actual_hash} != expected {expected_hash}")
        decoded[raw_name] = data

    native_name = delivery["nativeFile"]
    pack_name = delivery["packFile"]
    native_archive = verify_zip(native_name, decoded[native_name])
    if len(native_archive.infolist()) != archive_report.get("entries"):
        raise RuntimeError(f"{native_name}: native entry count does not match archive-audit.json")
    pack_archive = verify_zip(pack_name, decoded[pack_name])
    if len(pack_archive.infolist()) != delivery.get("packEntries"):
        raise RuntimeError(f"{pack_name}: pack entry count does not match delivery-audit.json")
    if pack_archive.read(native_name) != decoded[native_name]:
        raise RuntimeError(f"{pack_name}: packaged native bytes differ from the native deliverable")
    manifest = json.loads(pack_archive.read("pack-manifest.json"))
    verified_members = 0
    for row in manifest.get("members", []):
        data = pack_archive.read(row["path"])
        if len(data) != row["bytes"] or sha(data) != row["sha256"]:
            raise RuntimeError(f"{pack_name}: member verification failed for {row['path']}")
        verified_members += 1
    if verified_members != delivery.get("manifestMemberHashesVerified"):
        raise RuntimeError(f"{pack_name}: manifest member count does not match delivery-audit.json")

    for raw_name, data in decoded.items():
        target = SOURCE / raw_name
        if target.exists() and target.read_bytes() != data:
            raise RuntimeError(f"Refusing to overwrite different existing file: {target}")
    for raw_name, data in decoded.items():
        target = SOURCE / raw_name
        if not target.exists():
            target.write_bytes(data)

    checksum_count = verify_checksums()
    result = {
        "status": "PASS",
        "restored": [{"path": f"docs/operator-control-concepts/{name}", "bytes": len(data), "sha256": sha(data)}
                     for name, data in sorted(decoded.items())],
        "nativeEntriesVerified": len(native_archive.infolist()),
        "packEntriesVerified": len(pack_archive.infolist()),
        "packMemberHashesVerified": verified_members,
        "checksumEntriesVerified": checksum_count,
        "limitation": "Hashes and ZIP structure are verified; official Penpot import and rendering remain untested.",
    }
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(json.dumps({"status": "FAIL", "error": str(error)}, indent=2), file=sys.stderr)
        raise SystemExit(1)
