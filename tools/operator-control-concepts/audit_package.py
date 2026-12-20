"""Independent actual-ZIP, pack, and base64 delivery audits.

Does not import the scene generator or native writer. Standard library only.
"""
from __future__ import annotations

import base64
import hashlib
import json
import math
import re
import zipfile
from pathlib import Path
from xml.etree import ElementTree

NATIVE_NAME = "pluginjobrunner-operator-control-concepts.penpot"
PACK_NAME = "pluginjobrunner-operator-control-concepts-pack.zip"
README_NAME = "pluginjobrunner-operator-control-concepts-README.md"
NATIVE_B64_NAME = NATIVE_NAME + ".base64"
PACK_B64_NAME = PACK_NAME + ".base64"
ROOT_ID = "00000000-0000-0000-0000-000000000000"
FILE_VERSION = 67
BOARD_WIDTH = 1440
BOARD_HEIGHT = 1024
EXPECTED_FEATURES = {"fdata/shape-data-type", "styles/v2", "layout/grid", "components/v2",
                     "plugins/runtime", "design-tokens/v1", "variants/v1"}
EXPECTED_PAGES = ["00 Comparison + evidence model", "01 A Operator cockpit",
                  "02 B Job ledger + evidence detail", "03 C Schedule observer + editor concept",
                  "04 D Execution topology", "05 E Plugin runtime + security catalog",
                  "06 Shared controls + action safety"]
PREVIEWS = [f"{i:02d}.svg" for i in range(7)]
CORE_PACK_MEMBERS = [NATIVE_NAME, README_NAME, "archive-audit.json", "archive-audit.md", "preview.html",
                     "validation-report.json", "validation-report.md"] + [f"previews/{x}" for x in PREVIEWS]
PACK_MEMBERS = sorted(CORE_PACK_MEMBERS + ["pack-manifest.json"])
UUID_RE = re.compile(r"^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$")
COLOR_RE = re.compile(r"^#[0-9A-Fa-f]{6}([0-9A-Fa-f]{2})?$")
IDENTITY = {"a": 1, "b": 0, "c": 0, "d": 1, "e": 0, "f": 0}
BASE_KEYS = {"id", "name", "type", "selrect", "points", "transform", "transformInverse", "parentId", "frameId"}
GEOM_KEYS = {"x", "y", "width", "height"}
RECT_KEYS = {"x", "y", "width", "height", "x1", "y1", "x2", "y2"}


def sha_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha(path: Path) -> str:
    return sha_bytes(path.read_bytes())


def dump(path: Path, value: object) -> None:
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def load(data: bytes) -> object:
    return json.loads(data.decode("utf-8"))


def finite(value: object) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(float(value))


def uuid_ok(value: object, root: bool = False) -> bool:
    return isinstance(value, str) and ((root and value == ROOT_ID) or bool(UUID_RE.fullmatch(value)))


def plain_text(content: object) -> str:
    if not isinstance(content, dict):
        return ""
    lines = []
    for ps in content.get("children", []):
        if not isinstance(ps, dict):
            continue
        for paragraph in ps.get("children", []):
            if isinstance(paragraph, dict):
                lines.append("".join(str(node.get("text", "")) for node in paragraph.get("children", []) if isinstance(node, dict)))
    return "\n".join(lines)


class Checks:
    def __init__(self) -> None:
        self.passed = 0
        self.failures: list[dict[str, str]] = []

    def check(self, condition: bool, name: str, context: str = "") -> None:
        if condition:
            self.passed += 1
        else:
            self.failures.append({"check": name, "context": context})

    @property
    def failed(self) -> int:
        return len(self.failures)

    @property
    def status(self) -> str:
        return "PASS" if not self.failures else "FAIL"


def write_zip(path: Path, members: list[tuple[str, bytes]]) -> None:
    with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for name, data in members:
            info = zipfile.ZipInfo(name, date_time=(1980, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o600 << 16
            archive.writestr(info, data)


def check_text(content: object, checks: Checks, context: str) -> None:
    checks.check(isinstance(content, dict) and content.get("type") == "root", "text root", context)
    if not isinstance(content, dict):
        return
    sets = content.get("children")
    checks.check(isinstance(sets, list) and bool(sets), "paragraph sets", context)
    if not isinstance(sets, list):
        return
    for ps in sets:
        checks.check(isinstance(ps, dict) and ps.get("type") == "paragraph-set", "paragraph-set type", context)
        if not isinstance(ps, dict):
            continue
        paragraphs = ps.get("children")
        checks.check(isinstance(paragraphs, list) and bool(paragraphs), "paragraphs", context)
        if not isinstance(paragraphs, list):
            continue
        for paragraph in paragraphs:
            checks.check(isinstance(paragraph, dict) and paragraph.get("type") == "paragraph", "paragraph type", context)
            if not isinstance(paragraph, dict):
                continue
            nodes = paragraph.get("children")
            checks.check(isinstance(nodes, list) and bool(nodes), "text nodes", context)
            if not isinstance(nodes, list):
                continue
            for node in nodes:
                checks.check(isinstance(node, dict) and isinstance(node.get("text"), str), "text leaf", context)
                if isinstance(node, dict):
                    for key in ("fontSize", "fontWeight", "fontStyle", "lineHeight", "letterSpacing"):
                        checks.check(key not in node or isinstance(node[key], str), f"text style {key}", context)
                    fills = node.get("fills", [])
                    checks.check(isinstance(fills, list), "text fills", context)
                    if isinstance(fills, list):
                        for item in fills:
                            checks.check(isinstance(item, dict) and isinstance(item.get("fillColor"), str) and bool(COLOR_RE.fullmatch(item["fillColor"])), "text fill color", context)


def audit_archive(dist: Path) -> dict:
    checks = Checks()
    native = dist / NATIVE_NAME
    raw = native.read_bytes()
    checks.check(raw.startswith(b"PK\x03\x04"), "native ZIP signature", NATIVE_NAME)
    pages: dict[str, dict] = {}
    shapes_by_page: dict[str, dict[str, dict]] = {}
    entry_sizes: dict[str, int] = {}
    total_text_bytes = 0
    max_entry = 0
    with zipfile.ZipFile(native) as archive:
        infos = archive.infolist()
        names = [info.filename for info in infos]
        checks.check(archive.testzip() is None, "native CRC", NATIVE_NAME)
        checks.check(len(names) == len(set(names)), "unique native entries", NATIVE_NAME)
        checks.check(len(infos) <= 500000, "ZIP entry limit", str(len(infos)))
        manifest = load(archive.read("manifest.json"))
        checks.check(manifest.get("type") == "penpot/export-files" and manifest.get("version") == 1, "manifest identity", NATIVE_NAME)
        checks.check("vibe-scene-builder" in manifest.get("generatedBy", ""), "honest generator", NATIVE_NAME)
        files = manifest.get("files", [])
        checks.check(isinstance(files, list) and len(files) == 1, "one manifest file", NATIVE_NAME)
        file_id = files[0]["id"]
        checks.check(uuid_ok(file_id), "file UUID", file_id)
        checks.check(set(files[0].get("features", [])) == EXPECTED_FEATURES, "manifest features", file_id)
        file_path = f"files/{file_id}.json"
        file_data = load(archive.read(file_path))
        for key in ("id", "name", "revn", "vern", "createdAt", "modifiedAt", "isShared", "version", "features", "migrations", "options"):
            checks.check(key in file_data, "file required key", key)
        checks.check(file_data.get("id") == file_id and file_data.get("version") == FILE_VERSION, "file ID and version", file_path)
        checks.check(set(file_data.get("features", [])) == EXPECTED_FEATURES, "file features", file_path)
        migrations = json.loads((Path(__file__).resolve().parent / "migrations.json").read_text(encoding="utf-8"))
        checks.check(file_data.get("migrations") == migrations and len(migrations) == 88, "ordered migrations", str(len(migrations)))
        checks.check(file_data.get("options") == {"baseFontSize": "16px", "componentsV2": True}, "file options", file_path)
        page_re = re.compile(rf"^files/{re.escape(file_id)}/pages/([0-9a-f-]+)\.json$")
        shape_re = re.compile(rf"^files/{re.escape(file_id)}/pages/([0-9a-f-]+)/([0-9a-f-]+)\.json$")
        for info in infos:
            name = info.filename
            size = info.file_size
            entry_sizes[name] = size
            max_entry = max(max_entry, size)
            total_text_bytes += size
            checks.check(size <= 20 * 1024 * 1024, "text entry limit", f"{name}:{size}")
            if name in {"manifest.json", file_path}:
                continue
            page_match = page_re.fullmatch(name)
            shape_match = shape_re.fullmatch(name)
            checks.check(bool(page_match or shape_match), "recognized v3 path", name)
            if page_match:
                page_id = page_match.group(1)
                page = load(archive.read(name))
                pages[page_id] = page
                checks.check(page.get("id") == page_id and uuid_ok(page_id), "page ID", name)
                checks.check(isinstance(page.get("name"), str) and isinstance(page.get("index"), int), "page name and index", name)
                checks.check("objects" not in page, "externalized page objects", name)
                checks.check(isinstance(page.get("background"), str) and bool(COLOR_RE.fullmatch(page["background"])), "page background", name)
            elif shape_match:
                page_id, shape_id = shape_match.groups()
                shape = load(archive.read(name))
                shapes_by_page.setdefault(page_id, {})[shape_id] = shape
        checks.check(total_text_bytes <= 500 * 1024 * 1024, "total text limit", str(total_text_bytes))
        checks.check(len(pages) == 7, "seven pages", str(len(pages)))
        ordered = sorted(pages.values(), key=lambda page: page.get("index", -1))
        checks.check([p.get("name") for p in ordered] == EXPECTED_PAGES, "page names and order", "pages")
        checks.check([p.get("index") for p in ordered] == list(range(7)), "page indexes", "pages")
        checks.check(set(shapes_by_page) == set(pages), "shape page set", "pages")
        total_shapes = 0
        total_layers = 0
        total_text_layers = 0
        page_metrics = []
        for page in ordered:
            page_id = page["id"]
            page_name = page["name"]
            objects = shapes_by_page.get(page_id, {})
            total_shapes += len(objects)
            checks.check(ROOT_ID in objects, "root present", page_name)
            if ROOT_ID not in objects:
                continue
            root_children = objects[ROOT_ID].get("shapes", [])
            checks.check(isinstance(root_children, list) and len(root_children) == 1, "one root board", page_name)
            if not isinstance(root_children, list) or len(root_children) != 1 or root_children[0] not in objects:
                continue
            board_id = root_children[0]
            board = objects[board_id]
            checks.check(board.get("type") == "frame" and board.get("parentId") == ROOT_ID and board.get("frameId") == ROOT_ID, "board references", page_name)
            checks.check(board.get("width") == BOARD_WIDTH and board.get("height") == BOARD_HEIGHT, "board dimensions", page_name)
            children = board.get("shapes", [])
            checks.check(isinstance(children, list) and len(children) == len(objects)-2, "board child count", page_name)
            checks.check(len(children) == len(set(children)) and set(children) == set(objects)-{ROOT_ID, board_id}, "board exact children", page_name)
            total_layers += len(objects)-2
            text_boxes = []
            all_text = []
            for shape_id, shape in objects.items():
                context = f"{page_name}/{shape.get('name', shape_id)}"
                checks.check(shape.get("id") == shape_id and uuid_ok(shape_id, True), "shape ID", context)
                checks.check(shape.get("pageId") == page_id, "shape page ID", context)
                checks.check(BASE_KEYS <= set(shape) and GEOM_KEYS <= set(shape), "required shape keys", context)
                checks.check(shape.get("type") in {"frame", "rect", "circle", "text"}, "editable type", context)
                checks.check(shape.get("parentId") in objects and shape.get("frameId") in objects, "references resolve", context)
                checks.check(all(finite(shape.get(key)) for key in GEOM_KEYS), "finite geometry", context)
                if not all(finite(shape.get(key)) for key in GEOM_KEYS):
                    continue
                x, y, w, h = (float(shape[key]) for key in ("x", "y", "width", "height"))
                checks.check(w > 0 and h > 0, "positive dimensions", context)
                if shape_id != ROOT_ID:
                    checks.check(x >= 0 and y >= 0 and x+w <= BOARD_WIDTH+0.01 and y+h <= BOARD_HEIGHT+0.01, "inside board", context)
                selrect = shape.get("selrect")
                checks.check(isinstance(selrect, dict) and RECT_KEYS <= set(selrect), "selrect keys", context)
                if isinstance(selrect, dict):
                    expected = {"x": x, "y": y, "width": w, "height": h, "x1": x, "y1": y, "x2": x+w, "y2": y+h}
                    for key, value in expected.items():
                        checks.check(finite(selrect.get(key)) and abs(float(selrect[key])-value) <= 0.002, f"selrect {key}", context)
                points = shape.get("points")
                checks.check(isinstance(points, list) and len(points) == 4, "four points", context)
                if isinstance(points, list) and len(points) == 4:
                    expected_points = [(x,y),(x+w,y),(x+w,y+h),(x,y+h)]
                    for point, expected_point in zip(points, expected_points):
                        checks.check(isinstance(point, dict) and finite(point.get("x")) and finite(point.get("y")) and abs(float(point["x"])-expected_point[0]) <= 0.002 and abs(float(point["y"])-expected_point[1]) <= 0.002, "point geometry", context)
                checks.check(shape.get("transform") == IDENTITY and shape.get("transformInverse") == IDENTITY, "identity transforms", context)
                checks.check(not any(key.startswith("layout") for key in shape), "optional layout attrs absent", context)
                fills = shape.get("fills", [])
                checks.check(isinstance(fills, list), "fills array", context)
                if isinstance(fills, list):
                    for item in fills:
                        checks.check(isinstance(item, dict) and isinstance(item.get("fillColor"), str) and bool(COLOR_RE.fullmatch(item["fillColor"])) and finite(item.get("fillOpacity")), "fill values", context)
                strokes = shape.get("strokes", [])
                checks.check(isinstance(strokes, list) and len(strokes) <= 2, "strokes array", context)
                if isinstance(strokes, list):
                    for item in strokes:
                        checks.check(isinstance(item, dict) and len({"strokeColor", "strokeColorGradient", "strokeImage"} & set(item)) == 1, "stroke color source", context)
                        checks.check(isinstance(item, dict) and item.get("strokeStyle") in {"solid", "dotted", "dashed", "mixed"} and item.get("strokeAlignment") in {"center", "inner", "outer"} and finite(item.get("strokeWidth")), "stroke values", context)
                if shape.get("type") == "frame":
                    frame_children = shape.get("shapes")
                    checks.check(isinstance(frame_children, list) and bool(frame_children) and all(child in objects for child in frame_children), "frame children", context)
                if shape_id not in {ROOT_ID, board_id}:
                    checks.check(shape.get("parentId") == board_id and shape.get("frameId") == board_id and "shapes" not in shape, "flat leaf", context)
                if shape.get("type") == "text":
                    total_text_layers += 1
                    checks.check(shape.get("growType") == "fixed", "fixed text", context)
                    content = shape.get("content")
                    check_text(content, checks, context)
                    value = plain_text(content)
                    checks.check(bool(value.strip()), "nonempty text", context)
                    all_text.append(value)
                    text_boxes.append((shape, value))
                    style = content["children"][0]["children"][0]["children"][0]
                    size = float(style.get("fontSize", 14))
                    line_height = float(style.get("lineHeight", 1.25))
                    lines = value.split("\n")
                    checks.check(len(lines)*size*line_height+3 <= h+2, "text vertical budget", context)
                    checks.check(max((len(line) for line in lines), default=0)*size*0.54 <= w+4, "text horizontal budget", context)
            collisions = []
            for index, (left, _) in enumerate(text_boxes):
                for right, _ in text_boxes[index+1:]:
                    ow = min(float(left["x"])+float(left["width"]), float(right["x"])+float(right["width"]))-max(float(left["x"]), float(right["x"]))
                    oh = min(float(left["y"])+float(left["height"]), float(right["y"])+float(right["height"]))-max(float(left["y"]), float(right["y"]))
                    if ow > 0.5 and oh > 0.5:
                        collisions.append([left["name"], right["name"]])
                        checks.check(False, "text collision", f"{page_name}:{left['name']} <> {right['name']}")
            joined = "\n".join(all_text)
            for label in ("CURRENT", "PROPOSED", "EXAMPLE DATA"):
                checks.check(label in joined, f"{label} label", page_name)
            page_metrics.append({"id": page_id, "name": page_name, "shapesIncludingRootBoard": len(objects),
                                 "editableChildLayers": len(objects)-2, "textLayers": len(text_boxes), "textCollisions": collisions})
        checks.check(len(infos) == 2+len(pages)+total_shapes, "entry count reconciles", str(len(infos)))
        checks.check(total_layers > 0 and total_shapes > 14, "editable content present", str(total_layers))
    report = {"status": checks.status, "audit": "independent-actual-native-zip", "nativeFile": NATIVE_NAME,
              "nativeSha256": sha_bytes(raw), "formatReference": "penpot/penpot@55fb8c46fcb3a5d496538fb14433e854468fbf5a",
              "checksPassed": checks.passed, "checksFailed": checks.failed, "failures": checks.failures,
              "entries": len(entry_sizes), "shapeEntriesIncludingRootsBoards": total_shapes,
              "editableChildLayers": total_layers, "textLayers": total_text_layers,
              "largestEntryBytes": max_entry, "totalTextBytes": total_text_bytes,
              "importLimits": {"maxZipEntries": 500000, "maxTextEntryBytes": 20*1024*1024,
                               "maxTextTotalBytes": 500*1024*1024, "maxBinaryEntryBytes": 100*1024*1024},
              "pages": page_metrics,
              "staticSchemaNotes": ["Required base and geometry keys checked for every emitted shape.",
                                    "Frame, rect, circle and text attributes checked for the implemented subset.",
                                    "All layout and layout-child attributes are optional in the referenced schema; none are emitted.",
                                    "This is not execution of official Malli schemas or @penpot/library."],
              "limitations": ["No official @penpot/library execution.", "No actual Penpot import.",
                              "No Penpot rendering or visual inspection.", "Generated SVGs are not Penpot screenshots."]}
    dump(dist / "archive-audit.json", report)
    lines = ["# Independent native archive audit", "", f"**Status: {report['status']}**", "",
             f"- Checks passed: {checks.passed}", f"- Checks failed: {checks.failed}",
             f"- Native ZIP entries: {len(entry_sizes)}", f"- Shape entries including roots/boards: {total_shapes}",
             f"- Editable child layers: {total_layers}", f"- Text layers: {total_text_layers}",
             f"- Largest entry: {max_entry} bytes", f"- Total JSON text: {total_text_bytes} bytes",
             f"- Native SHA-256: `{report['nativeSha256']}`", "",
             "Actual ZIP bytes were opened; CRC, paths, every JSON entry, graph references, implemented schema subset, geometry, text budgets and collisions were checked.", "",
             "## Static schema notes", ""] + [f"- {x}" for x in report["staticSchemaNotes"]]
    lines += ["", "## Limitations", ""] + [f"- {x}" for x in report["limitations"]]
    if checks.failures:
        lines += ["", "## Failures", ""] + [f"- {x['check']}: {x['context']}" for x in checks.failures]
    (dist / "archive-audit.md").write_text("\n".join(lines)+"\n", encoding="utf-8")
    return report


def finalize_pack(dist: Path) -> Path:
    validation = json.loads((dist / "validation-report.json").read_text(encoding="utf-8"))
    archive = json.loads((dist / "archive-audit.json").read_text(encoding="utf-8"))
    if validation.get("status") != "PASS" or archive.get("status") != "PASS":
        raise RuntimeError("Refusing to pack failed audits")
    members = []
    manifest_members = []
    for relative in sorted(CORE_PACK_MEMBERS):
        data = (dist / relative).read_bytes()
        members.append((relative, data))
        manifest_members.append({"path": relative, "bytes": len(data), "sha256": sha_bytes(data)})
    manifest = {"type": "vibe-pack-manifest", "version": 1,
                "hashScope": "Every pack member except pack-manifest.json itself", "members": manifest_members}
    manifest_data = (json.dumps(manifest, indent=2, ensure_ascii=False)+"\n").encode("utf-8")
    (dist / "pack-manifest.json").write_bytes(manifest_data)
    members.append(("pack-manifest.json", manifest_data))
    pack = dist / PACK_NAME
    write_zip(pack, sorted(members))
    return pack


def encode_base64_members(dist: Path) -> list[dict]:
    rows = []
    for raw_name, b64_name in ((NATIVE_NAME, NATIVE_B64_NAME), (PACK_NAME, PACK_B64_NAME)):
        raw = (dist / raw_name).read_bytes()
        encoded = base64.b64encode(raw).decode("ascii")
        text = "\n".join(encoded[i:i+76] for i in range(0, len(encoded), 76)) + "\n"
        path = dist / b64_name
        path.write_text(text, encoding="ascii", newline="\n")
        rows.append({"path": b64_name, "bytes": path.stat().st_size, "sha256": sha(path),
                     "decodedBytes": len(raw), "decodedSha256": sha_bytes(raw)})
    return rows


def decode_base64_file(path: Path) -> bytes:
    compact = b"".join(path.read_bytes().split())
    return base64.b64decode(compact, validate=True)


def audit_delivery(dist: Path) -> dict:
    checks = Checks()
    pack = dist / PACK_NAME
    native = dist / NATIVE_NAME
    pack_raw = pack.read_bytes()
    native_raw = native.read_bytes()
    checks.check(pack_raw.startswith(b"PK\x03\x04"), "pack ZIP signature", PACK_NAME)
    with zipfile.ZipFile(pack) as archive:
        infos = archive.infolist()
        names = [info.filename for info in infos]
        checks.check(archive.testzip() is None, "pack CRC", PACK_NAME)
        checks.check(len(names) == len(set(names)), "unique pack entries", PACK_NAME)
        checks.check(sorted(names) == PACK_MEMBERS and len(infos) == 15, "exact pack members", str(len(infos)))
        manifest = load(archive.read("pack-manifest.json"))
        checks.check(manifest.get("type") == "vibe-pack-manifest" and manifest.get("version") == 1, "pack manifest identity", PACK_NAME)
        items = manifest.get("members", [])
        checks.check(isinstance(items, list) and len(items) == 14, "fourteen manifest members", str(len(items)))
        checks.check(sorted(item.get("path") for item in items) == sorted(set(PACK_MEMBERS)-{"pack-manifest.json"}), "manifest paths", PACK_NAME)
        member_rows = []
        for item in sorted(items, key=lambda item: item.get("path", "")):
            data = archive.read(item["path"])
            digest = sha_bytes(data)
            checks.check(item.get("bytes") == len(data) and item.get("sha256") == digest, "manifest bytes and hash", item["path"])
            member_rows.append({"path": item["path"], "bytes": len(data), "sha256": digest})
        checks.check(archive.read(NATIVE_NAME) == native_raw, "pack native identity", NATIVE_NAME)
        for preview in PREVIEWS:
            relative = f"previews/{preview}"
            root = ElementTree.fromstring(archive.read(relative))
            checks.check(root.tag.endswith("svg") and root.attrib.get("width") == "1440" and root.attrib.get("height") == "1024" and root.attrib.get("viewBox") == "0 0 1440 1024", "SVG root and dimensions", relative)
            checks.check(not any(node.tag.endswith("image") for node in root.iter()), "SVG no raster image", relative)
    readme = (dist / README_NAME).read_text(encoding="utf-8")
    for label in ("CURRENT", "PROPOSED", "EXAMPLE DATA"):
        checks.check(label in readme, "README evidence label", label)
    checks.check(sha_bytes(native_raw) in readme, "README native hash", README_NAME)
    checks.check("was not imported into Penpot" in readme and "not Penpot screenshots" in readme, "README compatibility limits", README_NAME)
    checks.check("## GitHub PR base64 representation" in readme and "decode_binaries.py" in readme and "not directly importable" in readme, "README base64 instructions", README_NAME)
    validation = json.loads((dist / "validation-report.json").read_text(encoding="utf-8"))
    archive_report = json.loads((dist / "archive-audit.json").read_text(encoding="utf-8"))
    checks.check(validation.get("status") == "PASS" and validation.get("checksFailed") == 0, "scene validation PASS", "validation-report.json")
    checks.check(archive_report.get("status") == "PASS" and archive_report.get("checksFailed") == 0, "archive audit PASS", "archive-audit.json")
    checks.check(validation.get("nativeSha256") == sha_bytes(native_raw) and archive_report.get("nativeSha256") == sha_bytes(native_raw), "report native hashes", NATIVE_NAME)
    base64_rows = []
    for raw_name, b64_name, raw in ((NATIVE_NAME, NATIVE_B64_NAME, native_raw), (PACK_NAME, PACK_B64_NAME, pack_raw)):
        path = dist / b64_name
        checks.check(path.is_file(), "base64 member exists", b64_name)
        decoded = decode_base64_file(path)
        checks.check(decoded == raw, "base64 exact decoded bytes", b64_name)
        base64_rows.append({"path": b64_name, "bytes": path.stat().st_size, "sha256": sha(path),
                            "decodedBytes": len(decoded), "decodedSha256": sha_bytes(decoded)})
    report = {"status": checks.status, "audit": "independent-final-pack-and-base64",
              "packFile": PACK_NAME, "packSha256": sha_bytes(pack_raw),
              "nativeFile": NATIVE_NAME, "nativeSha256": sha_bytes(native_raw),
              "checksPassed": checks.passed, "checksFailed": checks.failed, "failures": checks.failures,
              "packEntries": 15, "manifestMemberHashesVerified": len(member_rows), "members": member_rows,
              "base64Members": base64_rows,
              "scope": "Actual pack CRC, exact members, every manifest hash, native identity, SVG XML, README labels and limits, report hashes, and exact base64 decode bytes.",
              "limitations": ["Raw binaries are omitted from the PR tree; base64 siblings plus decode_binaries.py are committed by explicit delivery choice.",
                              "Delivery audit is outside the pack to avoid self-referential hashes.",
                              "No official @penpot/library execution, Penpot import or Penpot visual rendering was performed."]}
    dump(dist / "delivery-audit.json", report)
    lines = ["# Delivery audit", "", f"**Status: {report['status']}**", "",
             f"- Checks passed: {checks.passed}", f"- Checks failed: {checks.failed}",
             f"- Pack entries: 15", f"- Manifest member hashes verified: {len(member_rows)}",
             f"- Pack SHA-256: `{report['packSha256']}`", f"- Native SHA-256: `{report['nativeSha256']}`", "",
             report["scope"], "", "## Base64 members", "", "| Member | Text bytes | Text SHA-256 | Decoded SHA-256 |", "| --- | ---: | --- | --- |"]
    lines += [f"| {row['path']} | {row['bytes']} | `{row['sha256']}` | `{row['decodedSha256']}` |" for row in base64_rows]
    lines += ["", "## Pack members", "", "| Member | Bytes | SHA-256 |", "| --- | ---: | --- |"]
    lines += [f"| {row['path']} | {row['bytes']} | `{row['sha256']}` |" for row in member_rows]
    lines += ["", "## Limitations", ""] + [f"- {x}" for x in report["limitations"]]
    if checks.failures:
        lines += ["", "## Failures", ""] + [f"- {x['check']}: {x['context']}" for x in checks.failures]
    (dist / "delivery-audit.md").write_text("\n".join(lines)+"\n", encoding="utf-8")
    checksum_files = sorted(set(PACK_MEMBERS + [NATIVE_B64_NAME, PACK_B64_NAME, PACK_NAME,
                                                "delivery-audit.json", "delivery-audit.md"]))
    lines = [f"{sha(dist / relative)}  {relative}" for relative in checksum_files]
    (dist / "checksums.sha256").write_text("\n".join(lines)+"\n", encoding="ascii")
    return report


def run_all_audits(dist: Path) -> tuple[dict, dict]:
    archive = audit_archive(dist)
    if archive["status"] != "PASS":
        return archive, {"status": "NOT_RUN", "reason": "archive audit failed"}
    finalize_pack(dist)
    encode_base64_members(dist)
    delivery = audit_delivery(dist)
    return archive, delivery


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument("dist", type=Path)
    args = parser.parse_args()
    archive_result, delivery_result = run_all_audits(args.dist.resolve())
    print(json.dumps({"archive": {k: archive_result.get(k) for k in ("status", "checksPassed", "checksFailed")},
                      "delivery": {k: delivery_result.get(k) for k in ("status", "checksPassed", "checksFailed", "packSha256")}}, indent=2))
    if archive_result["status"] != "PASS" or delivery_result.get("status") != "PASS":
        raise SystemExit(1)
