"""Custom deterministic Penpot v3 candidate writer and scene validator.

This is not @penpot/library. It emits flat rect/circle/text children below one
board per page. Structural checks do not prove actual Penpot import compatibility.
"""
from __future__ import annotations

import json
import math
import re
import uuid
import zipfile
from collections import OrderedDict
from pathlib import Path
from typing import Any
from xml.sax.saxutils import escape

ROOT_ID = "00000000-0000-0000-0000-000000000000"
FILE_VERSION = 67
BOARD_WIDTH = 1440
BOARD_HEIGHT = 1024
FEATURES = [
    "fdata/shape-data-type", "styles/v2", "layout/grid", "components/v2",
    "plugins/runtime", "design-tokens/v1", "variants/v1",
]
IDENTITY = {"a": 1, "b": 0, "c": 0, "d": 1, "e": 0, "f": 0}
UUID_RE = re.compile(r"^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$")


def stable_id(namespace: str, key: str) -> str:
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "https://develapp.ai/pjr-operator-regenerated/" + namespace + "/" + key))


def num(value: float | int) -> float | int:
    value = round(float(value), 6)
    if abs(value - round(value)) < 1e-9:
        return int(round(value))
    return value


def compact_json(value: Any) -> bytes:
    return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":")).encode("utf-8")


def make_rect(x: float, y: float, width: float, height: float) -> dict[str, Any]:
    x, y, width, height = map(num, (x, y, width, height))
    return {"x": x, "y": y, "width": width, "height": height,
            "x1": x, "y1": y, "x2": num(float(x) + float(width)), "y2": num(float(y) + float(height))}


def make_points(x: float, y: float, width: float, height: float) -> list[dict[str, Any]]:
    x2, y2 = x + width, y + height
    return [{"x": num(x), "y": num(y)}, {"x": num(x2), "y": num(y)},
            {"x": num(x2), "y": num(y2)}, {"x": num(x), "y": num(y2)}]


def fill(color: str, opacity: float = 1) -> list[dict[str, Any]]:
    return [{"fillColor": color.upper(), "fillOpacity": num(opacity)}]


def stroke(color: str, width: float = 1, opacity: float = 1) -> list[dict[str, Any]]:
    return [{"strokeStyle": "solid", "strokeAlignment": "inner", "strokeWidth": num(width),
             "strokeColor": color.upper(), "strokeOpacity": num(opacity)}]


def text_content(text: str, color: str, size: float, weight: int, align: str, line_height: float) -> dict[str, Any]:
    style = {
        "fontId": "sourcesanspro", "fontFamily": "sourcesanspro",
        "fontVariantId": "regular" if weight == 400 else "bold",
        "fontSize": str(num(size)), "fontWeight": str(weight), "fontStyle": "normal",
        "lineHeight": str(num(line_height)), "letterSpacing": "0",
        "textDecoration": "none", "textTransform": "none", "fills": fill(color),
    }
    paragraphs = []
    for line in text.split("\n"):
        node_style = dict(style)
        node_style["text"] = line
        paragraphs.append({"type": "paragraph", "textAlign": align, "textDirection": "ltr",
                           "children": [node_style]})
    return {"type": "root", "verticalAlign": "top",
            "children": [{"type": "paragraph-set", "children": paragraphs}]}


def plain_text(content: dict[str, Any]) -> str:
    lines = []
    for paragraph_set in content.get("children", []):
        for paragraph in paragraph_set.get("children", []):
            lines.append("".join(node.get("text", "") for node in paragraph.get("children", [])))
    return "\n".join(lines)


class Scene:
    """One page with a root, one board, and flat editable child layers."""

    def __init__(self, file_id: str, page_key: str, name: str, background: str = "#0B0F14"):
        self.file_id = file_id
        self.id = stable_id(file_id, "page/" + page_key)
        self.key = page_key
        self.name = name
        self.background = background.upper()
        self.objects: OrderedDict[str, dict[str, Any]] = OrderedDict()
        self.names: set[str] = set()
        self.board_id = stable_id(file_id, f"page/{page_key}/board")
        root = self._base(ROOT_ID, "Root Frame", "frame", 0, 0, 0.01, 0.01, ROOT_ID, ROOT_ID)
        root.update({"fills": fill("#FFFFFF"), "strokes": [], "shapes": [self.board_id],
                     "r1": 0, "r2": 0, "r3": 0, "r4": 0,
                     "hideFillOnExport": False, "showContent": True})
        board = self._base(self.board_id, name, "frame", 0, 0, BOARD_WIDTH, BOARD_HEIGHT, ROOT_ID, ROOT_ID)
        board.update({"fills": fill(background), "strokes": [], "shapes": [],
                      "r1": 0, "r2": 0, "r3": 0, "r4": 0,
                      "hideFillOnExport": False, "showContent": True})
        self.objects[ROOT_ID] = root
        self.objects[self.board_id] = board

    def _base(self, shape_id: str, name: str, kind: str, x: float, y: float, width: float, height: float,
              parent_id: str, frame_id: str) -> dict[str, Any]:
        result = {
            "id": shape_id, "name": name, "type": kind,
            "x": num(x), "y": num(y), "width": num(width), "height": num(height),
            "rotation": 0, "selrect": make_rect(x, y, width, height),
            "points": make_points(x, y, width, height),
            "transform": dict(IDENTITY), "transformInverse": dict(IDENTITY),
            "parentId": parent_id, "frameId": frame_id,
            "constraintsH": "left", "constraintsV": "top",
        }
        if kind != "text":
            result["proportion"] = 1.0
            result["proportionLock"] = False
        return result

    def _unique_name(self, name: str) -> str:
        candidate = name
        index = 2
        while candidate in self.names:
            candidate = f"{name} {index}"
            index += 1
        self.names.add(candidate)
        return candidate

    def _add(self, name: str, kind: str, x: float, y: float, width: float, height: float) -> dict[str, Any]:
        unique = self._unique_name(name)
        shape_id = stable_id(self.file_id, f"page/{self.key}/shape/{unique}")
        shape = self._base(shape_id, unique, kind, x, y, width, height, self.board_id, self.board_id)
        shape["pageId"] = self.id
        self.objects[shape_id] = shape
        self.objects[self.board_id]["shapes"].append(shape_id)
        return shape

    def rect(self, name: str, x: float, y: float, width: float, height: float, color: str,
             border: str | None = None, border_width: float = 1, radius: float = 0, opacity: float = 1) -> str:
        shape = self._add(name, "rect", x, y, width, height)
        shape.update({"fills": fill(color, opacity), "strokes": stroke(border, border_width) if border else [],
                      "r1": num(radius), "r2": num(radius), "r3": num(radius), "r4": num(radius)})
        return shape["id"]

    def circle(self, name: str, x: float, y: float, width: float, height: float, color: str,
               border: str | None = None, border_width: float = 1, opacity: float = 1) -> str:
        shape = self._add(name, "circle", x, y, width, height)
        shape.update({"fills": fill(color, opacity), "strokes": stroke(border, border_width) if border else []})
        return shape["id"]

    def text(self, name: str, x: float, y: float, width: float, height: float, text: str,
             size: float = 14, color: str = "#E6EDF3", weight: int = 400,
             align: str = "left", line_height: float = 1.25) -> str:
        shape = self._add(name, "text", x, y, width, height)
        shape.update({"fills": [], "strokes": [], "growType": "fixed",
                      "content": text_content(text, color, size, weight, align, line_height)})
        return shape["id"]

    def line(self, name: str, x: float, y: float, width: float, color: str, height: float = 1) -> str:
        return self.rect(name, x, y, width, height, color)

    def all_text(self) -> str:
        return "\n".join(plain_text(obj["content"]) for obj in self.objects.values() if obj["type"] == "text")


def write_deterministic_zip(path: Path, entries: list[tuple[str, bytes]]) -> None:
    with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for name, data in entries:
            info = zipfile.ZipInfo(name, date_time=(1980, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o600 << 16
            archive.writestr(info, data)


def export_penpot(file_id: str, file_name: str, scenes: list[Scene], migrations: list[str],
                  output: Path, generated_by: str) -> dict[str, Any]:
    timestamp = "2026-12-19T00:00:00Z"
    manifest = {
        "type": "penpot/export-files", "version": 1, "generatedBy": generated_by,
        "referer": "vibe-scene-builder", "relations": [],
        "files": [{"id": file_id, "name": file_name, "features": FEATURES}],
    }
    file_data = {
        "id": file_id, "name": file_name, "revn": 0, "vern": 0,
        "createdAt": timestamp, "modifiedAt": timestamp, "isShared": False,
        "version": FILE_VERSION, "features": FEATURES, "migrations": migrations,
        "options": {"baseFontSize": "16px", "componentsV2": True},
    }
    entries: list[tuple[str, bytes]] = [("manifest.json", compact_json(manifest)),
                                        (f"files/{file_id}.json", compact_json(file_data))]
    shape_entries = 0
    for index, scene in enumerate(scenes):
        page_path = f"files/{file_id}/pages/{scene.id}"
        page = {"id": scene.id, "name": scene.name, "index": index, "background": scene.background}
        entries.append((page_path + ".json", compact_json(page)))
        for shape_id, original in scene.objects.items():
            shape = dict(original)
            shape["pageId"] = scene.id
            entries.append((f"{page_path}/{shape_id}.json", compact_json(shape)))
            shape_entries += 1
    write_deterministic_zip(output, entries)
    return {"entries": len(entries), "shapeEntries": shape_entries, "migrationCount": len(migrations),
            "fileId": file_id, "generatedBy": generated_by}


def render_svg(scene: Scene) -> str:
    """Render a lightweight offline preview from the same scene model."""
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{BOARD_WIDTH}" height="{BOARD_HEIGHT}" viewBox="0 0 {BOARD_WIDTH} {BOARD_HEIGHT}">',
           f'<title>{escape(scene.name)}</title>',
           '<desc>Generated preview, not a Penpot screenshot. CURRENT, PROPOSED and EXAMPLE DATA are concept labels.</desc>',
           f'<rect x="0" y="0" width="{BOARD_WIDTH}" height="{BOARD_HEIGHT}" fill="{scene.background}"/>']
    for shape in scene.objects.values():
        if shape["id"] in (ROOT_ID, scene.board_id):
            continue
        x, y, w, h = (float(shape[k]) for k in ("x", "y", "width", "height"))
        name = escape(shape.get("name", ""))
        if shape["type"] == "rect":
            f = (shape.get("fills") or [{}])[0]
            s = (shape.get("strokes") or [{}])[0]
            out.append(f'<rect id="{name}" x="{num(x)}" y="{num(y)}" width="{num(w)}" height="{num(h)}" rx="{num(shape.get("r1", 0))}" fill="{f.get("fillColor", "#000000")}" fill-opacity="{f.get("fillOpacity", 1)}"' +
                       (f' stroke="{s.get("strokeColor")}" stroke-width="{s.get("strokeWidth", 1)}"' if s.get("strokeColor") else '') + '/>')
        elif shape["type"] == "circle":
            f = (shape.get("fills") or [{}])[0]
            s = (shape.get("strokes") or [{}])[0]
            out.append(f'<ellipse id="{name}" cx="{num(x+w/2)}" cy="{num(y+h/2)}" rx="{num(w/2)}" ry="{num(h/2)}" fill="{f.get("fillColor", "#000000")}" fill-opacity="{f.get("fillOpacity", 1)}"' +
                       (f' stroke="{s.get("strokeColor")}" stroke-width="{s.get("strokeWidth", 1)}"' if s.get("strokeColor") else '') + '/>')
        elif shape["type"] == "text":
            content = shape.get("content", {})
            paragraph_set = (content.get("children") or [{}])[0]
            paragraphs = paragraph_set.get("children") or []
            first_nodes = (paragraphs[0].get("children") or [{}]) if paragraphs else [{}]
            style = first_nodes[0] if first_nodes else {}
            size = float(style.get("fontSize", 14))
            lh = float(style.get("lineHeight", 1.25)) * size
            color = ((style.get("fills") or [{}])[0]).get("fillColor", "#E6EDF3")
            weight = style.get("fontWeight", "400")
            align = paragraphs[0].get("textAlign", "left") if paragraphs else "left"
            anchor = {"left": "start", "center": "middle", "right": "end"}.get(align, "start")
            tx = x if align == "left" else (x + w / 2 if align == "center" else x + w)
            out.append(f'<text id="{name}" x="{num(tx)}" y="{num(y+size)}" fill="{color}" font-family="Source Sans Pro,Arial,sans-serif" font-size="{num(size)}" font-weight="{weight}" text-anchor="{anchor}">')
            for p_index, paragraph in enumerate(paragraphs):
                value = "".join(n.get("text", "") for n in paragraph.get("children", []))
                dy = 0 if p_index == 0 else lh
                out.append(f'<tspan x="{num(tx)}" dy="{num(dy)}">{escape(value)}</tspan>')
            out.append('</text>')
    out.append('</svg>')
    return "\n".join(out) + "\n"


class Validator:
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


def validate_scene(scene: Scene, validator: Validator) -> dict[str, Any]:
    objects = scene.objects
    board = objects[scene.board_id]
    validator.check(len(objects) >= 3, "page has editable content", scene.name)
    validator.check(objects[ROOT_ID]["shapes"] == [scene.board_id], "root points to board", scene.name)
    validator.check(board["parentId"] == ROOT_ID and board["frameId"] == ROOT_ID, "board root references", scene.name)
    validator.check(board["width"] == BOARD_WIDTH and board["height"] == BOARD_HEIGHT, "board dimensions", scene.name)
    validator.check(len(board["shapes"]) == len(objects) - 2, "board child count", scene.name)
    text_boxes = []
    for shape_id, shape in objects.items():
        ctx = f"{scene.name}/{shape.get('name', shape_id)}"
        validator.check(shape_id == ROOT_ID or bool(UUID_RE.fullmatch(shape_id)), "UUID shape id", ctx)
        validator.check(shape.get("type") in {"frame", "rect", "circle", "text"}, "supported editable type", ctx)
        validator.check(shape.get("parentId") in objects, "parent reference resolves", ctx)
        validator.check(shape.get("frameId") in objects, "frame reference resolves", ctx)
        if shape_id not in (ROOT_ID, scene.board_id):
            validator.check(shape.get("parentId") == scene.board_id and shape.get("frameId") == scene.board_id,
                            "flat child references", ctx)
            validator.check("shapes" not in shape, "flat child is leaf", ctx)
        for key in ("x", "y", "width", "height"):
            value = shape.get(key)
            validator.check(isinstance(value, (int, float)) and math.isfinite(float(value)), f"finite {key}", ctx)
        x, y, w, h = (float(shape[k]) for k in ("x", "y", "width", "height"))
        validator.check(w > 0 and h > 0, "positive dimensions", ctx)
        expected = make_rect(x, y, w, h)
        for key, value in expected.items():
            validator.check(abs(float(shape["selrect"].get(key, -999)) - float(value)) <= 0.002, f"selrect {key}", ctx)
        validator.check(shape.get("transform") == IDENTITY and shape.get("transformInverse") == IDENTITY,
                        "identity transforms", ctx)
        if shape_id != ROOT_ID:
            validator.check(x >= 0 and y >= 0 and x + w <= BOARD_WIDTH + 0.01 and y + h <= BOARD_HEIGHT + 0.01,
                            "shape inside board", ctx)
        if shape["type"] == "text":
            value = plain_text(shape.get("content", {}))
            validator.check(bool(value.strip()), "text not empty", ctx)
            text_boxes.append((shape_id, shape, value))
            lines = value.split("\n")
            style = shape["content"]["children"][0]["children"][0]["children"][0]
            size = float(style.get("fontSize", 14))
            lh = float(style.get("lineHeight", 1.25))
            estimated_height = len(lines) * size * lh + 3
            validator.check(estimated_height <= h + 2, "text vertical budget", f"{ctx}: {estimated_height:.1f}>{h}")
            max_chars = max((len(line) for line in lines), default=0)
            estimated_width = max_chars * size * 0.54
            validator.check(estimated_width <= w + 4, "text horizontal budget", f"{ctx}: {estimated_width:.1f}>{w}")
    collisions = []
    for i, (left_id, left, _) in enumerate(text_boxes):
        for right_id, right, _ in text_boxes[i+1:]:
            ow = min(float(left["x"])+float(left["width"]), float(right["x"])+float(right["width"])) - max(float(left["x"]), float(right["x"]))
            oh = min(float(left["y"])+float(left["height"]), float(right["y"])+float(right["height"])) - max(float(left["y"]), float(right["y"]))
            if ow > 0.5 and oh > 0.5:
                collisions.append([left["name"], right["name"]])
                validator.check(False, "text collision", f"{scene.name}: {left['name']} <> {right['name']}")
    all_text = scene.all_text()
    for label in ("CURRENT", "PROPOSED", "EXAMPLE DATA"):
        validator.check(label in all_text, f"{label} label present", scene.name)
    return {"id": scene.id, "name": scene.name, "layers": len(objects)-2,
            "textLayers": len(text_boxes), "textCollisions": collisions}
