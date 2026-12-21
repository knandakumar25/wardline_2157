"""C# to GDScript translator for the cutscene and draw-code files in scripts/ui.

It reads one C# source file (a single `partial class` derived from a Godot control), parses a large
subset of C# (declarations, statements, expressions, interpolated strings, generics, lambdas,
switch expressions) and writes the GDScript twin beside it. It is a translator, not a compiler:
anything it cannot translate is written as a `# TODO(cs2gd): ...` line, which makes the GDScript fail
to compile so a person has to look at it. Every converted file is then checked by rendering the C#
and the GDScript version at the same timestamps and comparing the images (render_stage.gd and
compare_renders.py), so a wrong translation shows up as differing pixels.

Usage:
    python tools/convert/cs2gd.py scripts/ui/TokyoStage.cs            # writes scripts/ui/tokyo_stage.gd
    python tools/convert/cs2gd.py --stdout scripts/ui/TokyoStage.cs   # prints instead of writing

Rules of the translation (kept simple so the output is easy to review):
  * Names become snake_case; fields declared `static readonly` with constant values become CONSTANTS.
  * Expression-bodied properties (`public bool X => ...`) become methods named x(); callers in other
    translated files are rewritten to x() too (the set of such names is scanned from scripts/ui).
  * `WildfireText.Interpolate/SetText(key, $"..{x}..")` keep their template: "..{0}.." plus [x].
  * Other interpolated strings become "..%s.." % [x] (format specs :F1 / :D2 become %.1f / %02d).
  * int and float are tracked so Mathf.Min/Max/Clamp/PosMod pick the right GDScript function and a
    float remainder becomes fmod().
"""
from __future__ import annotations

import argparse
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

# --------------------------------------------------------------------------------------------
# Lexer
# --------------------------------------------------------------------------------------------


@dataclass
class Tok:
    """One lexical token. kind: id, num, str, istr, chr, op, doc, cmt, eof."""
    kind: str
    text: str
    parts: list | None = None  # for istr: list of str | (expr_source, format_spec)
    line: int = 0


OPS3 = ["<<=", ">>=", "??=", "..."]
OPS2 = ["=>", "==", "!=", "<=", ">=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=", "%=", "|=", "&=",
        "^=", "<<", ">>", "??", "?.", "::", "->"]


def lex(src: str) -> list[Tok]:
    """Splits C# source text into tokens; comments are kept so the parser can re-emit them."""
    toks: list[Tok] = []
    i, n, line = 0, len(src), 1
    while i < n:
        c = src[i]
        if c == "\n":
            line += 1
            i += 1
        elif c in " \t\r":
            i += 1
        elif src.startswith("///", i):
            j = src.find("\n", i)
            j = n if j < 0 else j
            toks.append(Tok("doc", src[i + 3:j].strip(), line=line))
            i = j
        elif src.startswith("//", i):
            j = src.find("\n", i)
            j = n if j < 0 else j
            toks.append(Tok("cmt", src[i + 2:j].strip(), line=line))
            i = j
        elif src.startswith("/*", i):
            j = src.find("*/", i + 2)
            j = n if j < 0 else j + 2
            toks.append(Tok("cmt", re.sub(r"\s+", " ", src[i + 2:j - 2]).strip(), line=line))
            line += src.count("\n", i, j)
            i = j
        elif c == "#":  # preprocessor line
            j = src.find("\n", i)
            i = n if j < 0 else j
        elif c == '"' or (c in "$@" and re.match(r'[$@]{1,2}"', src[i:i + 3])):
            tok, i, extra = lex_string(src, i, line)
            line += extra
            toks.append(tok)
        elif c == "'":
            j = i + 1
            while src[j] != "'":
                j += 2 if src[j] == "\\" else 1
            toks.append(Tok("chr", src[i + 1:j], line=line))
            i = j + 1
        elif c.isdigit() or (c == "." and i + 1 < n and src[i + 1].isdigit()):
            m = re.compile(r"0[xX][0-9a-fA-F_]+[uUlL]*|(\d[\d_]*)?\.?\d[\d_]*([eE][+-]?\d+)?[fFdDmMuUlL]*").match(src, i)
            text = m.group(0)
            # "1.ToString" and "1..2" are not used; a trailing dot before an identifier is a member access.
            toks.append(Tok("num", text, line=line))
            i = m.end()
        elif c.isalpha() or c == "_" or c == "@":
            m = re.compile(r"@?[A-Za-z_][A-Za-z0-9_]*").match(src, i)
            toks.append(Tok("id", m.group(0).lstrip("@"), line=line))
            i = m.end()
        else:
            for op in OPS3:
                if src.startswith(op, i):
                    toks.append(Tok("op", op, line=line))
                    i += 3
                    break
            else:
                for op in OPS2:
                    if src.startswith(op, i):
                        toks.append(Tok("op", op, line=line))
                        i += 2
                        break
                else:
                    toks.append(Tok("op", c, line=line))
                    i += 1
    toks.append(Tok("eof", "", line=line))
    return toks


def lex_string(src: str, i: int, line: int) -> tuple[Tok, int, int]:
    """Lexes "...", @"...", $"..." and combinations; returns (token, next index, newlines consumed)."""
    interp = verbatim = False
    while src[i] in "$@":
        interp |= src[i] == "$"
        verbatim |= src[i] == "@"
        i += 1
    i += 1  # opening quote
    buf: list = []
    cur = ""
    start = i
    while True:
        c = src[i]
        if verbatim and c == '"' and src[i + 1:i + 2] == '"':
            cur += '"'
            i += 2
        elif c == '"':
            i += 1
            break
        elif c == "\\" and not verbatim:
            esc = src[i + 1]
            cur += {"n": "\n", "t": "\t", "r": "\r", "\\": "\\", '"': '"', "'": "'", "0": "\0"}.get(esc, esc)
            if esc == "u":
                cur = cur[:-1] + chr(int(src[i + 2:i + 6], 16))
                i += 4
            i += 2
        elif interp and c == "{" and src[i + 1] == "{":
            cur += "{"
            i += 2
        elif interp and c == "}" and src[i + 1] == "}":
            cur += "}"
            i += 2
        elif interp and c == "{":
            depth, j = 1, i + 1
            while depth:
                ch = src[j]
                if ch == '"':
                    k = j + 1
                    while src[k] != '"':
                        k += 2 if src[k] == "\\" else 1
                    j = k
                elif ch == "{":
                    depth += 1
                elif ch == "}":
                    depth -= 1
                j += 1
            body = src[i + 1:j - 1]
            fmt = ""
            # A format spec starts at the last top-level ':' that is not part of '?:' or '::'.
            m = re.search(r"(?<![?:]):(?!:)([A-Za-z0-9.,#]*)$", body)
            if m and "?" not in body[:m.start()].split('"')[-1] if False else m:
                if not re.search(r"\?[^:]*$", body[:m.start()]):
                    fmt = m.group(1)
                    body = body[:m.start()]
            if cur:
                buf.append(cur)
                cur = ""
            buf.append((body.strip(), fmt))
            i = j
        else:
            cur += c
            i += 1
    newlines = src.count("\n", start, i)
    if interp:
        if cur:
            buf.append(cur)
        return Tok("istr", "", parts=buf, line=line), i, newlines
    return Tok("str", cur, line=line), i, newlines


# --------------------------------------------------------------------------------------------
# Naming and API tables
# --------------------------------------------------------------------------------------------

PRIMS = {"int": "int", "long": "int", "uint": "int", "short": "int", "byte": "int", "ulong": "int",
         "float": "float", "double": "float", "decimal": "float", "bool": "bool", "string": "String",
         "char": "String", "object": "Variant", "void": "void"}


def snake(name: str) -> str:
    """PascalCase / camelCase to snake_case ("DrawTextureRectRegion" -> "draw_texture_rect_region")."""
    if name.startswith("_"):
        return "_" + snake(name[1:])
    s = re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", name)
    s = re.sub(r"([A-Z]+)([A-Z][a-z])", r"\1_\2", s)
    return s.lower()


def upper_snake(name: str) -> str:
    """CamelCase to UPPER_SNAKE for constants and enum members."""
    return snake(name).upper()


# Godot lifecycle overrides.
OVERRIDES = {"_Ready": "_ready", "_Draw": "_draw", "_Process": "_process", "_PhysicsProcess": "_physics_process",
             "_Input": "_input", "_UnhandledInput": "_unhandled_input", "_ExitTree": "_exit_tree",
             "_EnterTree": "_enter_tree", "_Notification": "_notification", "_GuiInput": "_gui_input",
             "_UnhandledKeyInput": "_unhandled_key_input", "_Init": "_init"}

# Static Godot members whose GDScript spelling is not the plain snake/upper rule.
STATIC_MEMBERS = {
    "Mathf.Pi": "PI", "Mathf.Tau": "TAU", "Mathf.Inf": "INF", "Mathf.E": "exp(1.0)",
    "Colors.White": "Color.WHITE", "Colors.Black": "Color.BLACK", "Colors.Transparent": "Color.TRANSPARENT",
    "Vector2.Zero": "Vector2.ZERO", "Vector2.One": "Vector2.ONE", "Vector2.Up": "Vector2.UP",
    "Vector2.Down": "Vector2.DOWN", "Vector2.Left": "Vector2.LEFT", "Vector2.Right": "Vector2.RIGHT",
    "Vector2.Inf": "Vector2.INF",
    "HorizontalAlignment.Left": "HORIZONTAL_ALIGNMENT_LEFT", "HorizontalAlignment.Center": "HORIZONTAL_ALIGNMENT_CENTER",
    "HorizontalAlignment.Right": "HORIZONTAL_ALIGNMENT_RIGHT", "HorizontalAlignment.Fill": "HORIZONTAL_ALIGNMENT_FILL",
    "VerticalAlignment.Top": "VERTICAL_ALIGNMENT_TOP", "VerticalAlignment.Center": "VERTICAL_ALIGNMENT_CENTER",
    "VerticalAlignment.Bottom": "VERTICAL_ALIGNMENT_BOTTOM",
    "Control.MouseFilterEnum.Ignore": "Control.MOUSE_FILTER_IGNORE", "MouseFilterEnum.Ignore": "Control.MOUSE_FILTER_IGNORE",
    "MouseFilterEnum.Stop": "Control.MOUSE_FILTER_STOP", "MouseFilterEnum.Pass": "Control.MOUSE_FILTER_PASS",
    "Control.LayoutPreset.FullRect": "Control.PRESET_FULL_RECT", "LayoutPreset.FullRect": "Control.PRESET_FULL_RECT",
    "Control.LayoutPreset.BottomWide": "Control.PRESET_BOTTOM_WIDE", "Control.LayoutPreset.TopWide": "Control.PRESET_TOP_WIDE",
    "Control.LayoutPreset.Center": "Control.PRESET_CENTER",
    "Control.SizeFlags.ExpandFill": "Control.SIZE_EXPAND_FILL", "SizeFlags.ExpandFill": "Control.SIZE_EXPAND_FILL",
    "Key.Escape": "KEY_ESCAPE", "Key.Space": "KEY_SPACE", "Key.Enter": "KEY_ENTER",
    "Tween.TransitionType.Sine": "Tween.TRANS_SINE", "Tween.EaseType.Out": "Tween.EASE_OUT",
    "Tween.EaseType.InOut": "Tween.EASE_IN_OUT", "Tween.TransitionType.Quad": "Tween.TRANS_QUAD",
    "Tween.TransitionType.Cubic": "Tween.TRANS_CUBIC", "Tween.EaseType.In": "Tween.EASE_IN",
    "TextServer.AutowrapMode.WordSmart": "TextServer.AUTOWRAP_WORD_SMART",
    "Node.ProcessModeEnum.Always": "Node.PROCESS_MODE_ALWAYS", "ProcessModeEnum.Always": "Node.PROCESS_MODE_ALWAYS",
    "Input.MouseModeEnum.Visible": "Input.MOUSE_MODE_VISIBLE",
    "TextureFilterEnum.Nearest": "CanvasItem.TEXTURE_FILTER_NEAREST", "TextureFilterEnum.Linear": "CanvasItem.TEXTURE_FILTER_LINEAR",
    "TextureFilterEnum.ParentNode": "CanvasItem.TEXTURE_FILTER_PARENT_NODE",
    "CanvasItem.TextureFilterEnum.Nearest": "CanvasItem.TEXTURE_FILTER_NEAREST",
}

# Mathf and related static calls with fixed GDScript names (arguments unchanged).
MATH_FIXED = {"Sin": "sin", "Cos": "cos", "Tan": "tan", "Sqrt": "sqrt", "Pow": "pow", "Atan2": "atan2",
              "Atan": "atan", "Asin": "asin", "Acos": "acos", "SmoothStep": "smoothstep", "Floor": "floorf",
              "Ceil": "ceilf", "Round": "roundf", "InverseLerp": "inverse_lerp", "Exp": "exp", "Log": "log",
              "DegToRad": "deg_to_rad", "RadToDeg": "rad_to_deg", "LerpAngle": "lerp_angle", "Remap": "remap",
              "MoveToward": "move_toward", "Sinh": "sinh", "Cosh": "cosh", "Tanh": "tanh"}

# Parameter order of Godot methods that are called with named arguments in the C# sources.
NAMED_PARAMS = {
    "DrawString": ["font", "pos", "text", "alignment", "width", "fontSize", "modulate"],
    "DrawRect": ["rect", "color", "filled", "width"],
    "DrawLine": ["from", "to", "color", "width", "antialiased"],
    "DrawArc": ["center", "radius", "startAngle", "endAngle", "pointCount", "color", "width", "antialiased"],
    "DrawTextureRect": ["texture", "rect", "tile", "modulate", "transpose"],
    "GetStringSize": ["text", "alignment", "width", "fontSize"],
    "DrawEnvironment": ["canvas", "family", "seconds", "aftermath", "drawBase"],
    "DrawOperative": ["canvas", "id", "feet", "height", "speaking"],
    "DrawCivilian": ["canvas", "feet", "height", "variant"],
    "DrawBoss": ["canvas", "family", "destination", "tint"],
}
DEFAULTS = {  # positional defaults filled in when a later named argument forces earlier ones
    "DrawString": {"alignment": "HORIZONTAL_ALIGNMENT_LEFT", "width": "-1", "fontSize": "16", "modulate": "Color.WHITE"},
    "DrawRect": {"filled": "true", "width": "-1.0"},
    "DrawLine": {"width": "-1.0"},
    "DrawTextureRect": {"tile": "false", "modulate": "Color.WHITE"},
    "GetStringSize": {"alignment": "HORIZONTAL_ALIGNMENT_LEFT", "width": "-1"},
    "DrawEnvironment": {"aftermath": "false", "drawBase": "true"},
    "DrawCivilian": {"variant": "0"},
    "DrawBoss": {"tint": "Color.WHITE"},
}
PARAM_RENAME = {"fontSize": "font_size", "startAngle": "start_angle", "endAngle": "end_angle", "pointCount": "point_count"}

LABEL_PROPS = {"Text": "text"}

# Godot enums that are global constants in GDScript (Key.Escape -> KEY_ESCAPE).
VARIANT_CONVERSIONS = {"AsString": "str", "AsInt32": "int", "AsInt64": "int", "AsDouble": "float", "AsSingle": "float", "AsBool": "bool"}
STR_METHODS = {"TrimEnd": "rstrip", "TrimStart": "lstrip", "StartsWith": "begins_with", "EndsWith": "ends_with",
               "ToUpper": "to_upper", "ToLower": "to_lower", "ToUpperInvariant": "to_upper", "ToLowerInvariant": "to_lower"}
ENUM_PREFIX = {"Key": "KEY_", "JoyButton": "JOY_BUTTON_", "MouseButton": "MOUSE_BUTTON_", "JoyAxis": "JOY_AXIS_"}
CONST_NAMES: set = set()
# Nested Godot enums: Control.LayoutPreset.TopRight -> Control.PRESET_TOP_RIGHT.
DOTTED_ENUMS = {"LayoutPreset": "PRESET_", "SizeFlags": "SIZE_", "MouseFilterEnum": "MOUSE_FILTER_",
                "ProcessModeEnum": "PROCESS_MODE_", "TextureFilterEnum": "TEXTURE_FILTER_", "TransitionType": "TRANS_",
                "EaseType": "EASE_", "MouseModeEnum": "MOUSE_MODE_", "AutowrapMode": "AUTOWRAP_",
                "OverrunBehavior": "OVERRUN_", "AlignmentMode": "ALIGNMENT_", "FocusModeEnum": "FOCUS_", "CursorShape": "CURSOR_"}
DOTTED_OWNER = {"LayoutPreset": "Control", "SizeFlags": "Control", "MouseFilterEnum": "Control", "ProcessModeEnum": "Node",
                "TextureFilterEnum": "CanvasItem", "AutowrapMode": "TextServer", "MouseModeEnum": "Input"}

# --------------------------------------------------------------------------------------------
# AST
# --------------------------------------------------------------------------------------------


@dataclass
class Node:
    """A generic AST node: kind plus named children."""
    k: str
    a: dict = field(default_factory=dict)

    def __getitem__(self, key):
        return self.a[key]

    def get(self, key, default=None):
        return self.a.get(key, default)


def N(k: str, **kw) -> Node:
    return Node(k, kw)


# --------------------------------------------------------------------------------------------
# Parser
# --------------------------------------------------------------------------------------------

BIN_PREC = {"??": 1, "||": 2, "&&": 3, "|": 4, "^": 5, "&": 6, "==": 7, "!=": 7, "<": 8, ">": 8, "<=": 8, ">=": 8,
            "is": 8, "as": 8, "<<": 9, ">>": 9, "+": 10, "-": 10, "*": 11, "/": 11, "%": 11}
ASSIGN_OPS = {"=", "+=", "-=", "*=", "/=", "%=", "|=", "&=", "^=", "<<=", ">>=", "??="}
MODIFIERS = {"public", "private", "protected", "internal", "static", "readonly", "override", "virtual", "sealed",
             "abstract", "partial", "const", "new", "unsafe", "async", "extern", "volatile"}
KNOWN_TYPES = set(PRIMS) | {"Vector2", "Vector2I", "Vector3", "Color", "Rect2", "Rect2I", "Texture2D", "Font", "Image",
                            "Transform2D", "Node", "Control", "Label", "Button", "Panel", "SpriteFrames", "StringName",
                            "NodePath", "Variant", "Tween", "AudioStream", "InputEvent", "PackedScene"}


class Parser:
    """Recursive-descent parser for the C# subset used in the UI files."""

    def __init__(self, toks: list[Tok]):
        self.t = toks
        self.p = 0

    # -- token helpers --
    def peek(self, off: int = 0) -> Tok:
        """Next significant token (comments are skipped in expressions)."""
        i = self.p
        count = 0
        while True:
            tok = self.t[i]
            if tok.kind in ("cmt", "doc"):
                i += 1
                continue
            if count == off:
                return tok
            count += 1
            i += 1

    def next(self) -> Tok:
        while self.t[self.p].kind in ("cmt", "doc"):
            self.p += 1
        tok = self.t[self.p]
        self.p += 1
        return tok

    def is_op(self, text: str, off: int = 0) -> bool:
        tok = self.peek(off)
        return tok.kind == "op" and tok.text == text

    def is_id(self, text: str, off: int = 0) -> bool:
        tok = self.peek(off)
        return tok.kind == "id" and tok.text == text

    def accept(self, text: str) -> bool:
        tok = self.peek()
        if tok.kind in ("op", "id") and tok.text == text:
            self.next()
            return True
        return False

    def expect(self, text: str) -> Tok:
        tok = self.next()
        if tok.text != text or tok.kind not in ("op", "id"):
            raise SyntaxError(f"line {tok.line}: expected {text!r} but found {tok.text!r}")
        return tok

    def take_comments(self) -> list[Tok]:
        """Consumes and returns the doc/comment tokens at the current position."""
        out = []
        while self.t[self.p].kind in ("cmt", "doc"):
            out.append(self.t[self.p])
            self.p += 1
        return out

    # -- types --
    def parse_type(self) -> str:
        """Parses a type reference and returns its C# spelling (e.g. "List<Vector2>", "Texture2D[]")."""
        tok = self.next()
        if tok.kind != "id":
            raise SyntaxError(f"line {tok.line}: type expected, found {tok.text!r}")
        name = tok.text
        while self.is_op(".") and self.peek(1).kind == "id":
            self.next()
            name += "." + self.next().text
        if self.is_op("<"):
            save = self.p
            try:
                self.next()
                args = [self.parse_type()]
                while self.accept(","):
                    args.append(self.parse_type())
                self.expect(">")
                name += "<" + ",".join(args) + ">"
            except SyntaxError:
                self.p = save
        if self.is_op("?") and not (self.peek(1).kind == "id" and False):
            # nullable only when not a ternary: a type is followed by an identifier or ) , > ;
            nxt = self.peek(1)
            if nxt.kind == "id" or (nxt.kind == "op" and nxt.text in (")", ",", ">", ";", "=", "[")):
                self.next()
        while self.is_op("[") and self.is_op("]", 1) or (self.is_op("[") and self.is_op(",", 1)):
            self.next()
            while not self.is_op("]"):
                self.next()
            self.next()
            name += "[]"
        return name

    def try_type_then(self, followers: tuple) -> str | None:
        """If a type followed by one of [followers] starts here, parses and returns it, else restores."""
        save = self.p
        try:
            ty = self.parse_type()
        except SyntaxError:
            self.p = save
            return None
        tok = self.peek()
        if tok.kind in ("id", "op") and tok.text in followers or ("id" in followers and tok.kind == "id"):
            return ty
        self.p = save
        return None

    # -- expressions --
    def parse_expr(self) -> Node:
        """Parses a full expression including assignment and the ternary operator."""
        left = self.parse_ternary()
        tok = self.peek()
        if tok.kind == "op" and tok.text in ASSIGN_OPS:
            self.next()
            right = self.parse_expr()
            return N("assign", op=tok.text, target=left, value=right)
        return left

    def parse_ternary(self) -> Node:
        cond = self.parse_binary(1)
        if self.is_op("?") and not self.is_op(".", 1):
            self.next()
            a = self.parse_expr()
            self.expect(":")
            b = self.parse_expr()
            return N("ternary", cond=cond, a=a, b=b)
        return cond

    def parse_binary(self, min_prec: int) -> Node:
        left = self.parse_unary()
        while True:
            tok = self.peek()
            op = tok.text if tok.kind in ("op", "id") else None
            if op not in BIN_PREC or (tok.kind == "id" and op not in ("is", "as")):
                break
            prec = BIN_PREC[op]
            if prec < min_prec:
                break
            self.next()
            if op == "is":
                negate = self.accept("not")
                if self.is_op("{"):  # type-less property pattern: x is { A: 1 }
                    left = self.parse_prop_pattern(left, None, negate)
                    continue
                nxt = self.peek()
                if nxt.kind in ("num", "str", "chr") or (nxt.kind == "id" and nxt.text in ("null", "true", "false", "not")) \
                        or (nxt.kind == "op" and nxt.text in ("-", "<", ">", "<=", ">=")):
                    terms = [self.parse_pattern_term(negate)]
                    while self.is_id("or") or self.is_id("and"):
                        joiner = self.next().text
                        terms.append((joiner, *self.parse_pattern_term(False)[1:]))
                    left = N("ispat", value=left, terms=terms)
                    continue
                save_type = self.p
                ty = self.parse_type()
                if self.is_op("{"):
                    left = self.parse_prop_pattern(left, ty, negate)
                    continue
                if self.is_id("or") and ty.split(".")[0] in ENUM_PREFIX | {"Key": 0}:
                    # `x is Key.A or Key.B`: the "type" is really an enum constant, so this is a constant pattern
                    self.p = save_type
                    terms = [self.parse_pattern_term(negate)]
                    while self.is_id("or") or self.is_id("and"):
                        joiner = self.next().text
                        terms.append((joiner, *self.parse_pattern_term(False)[1:]))
                    left = N("ispat", value=left, terms=terms)
                    continue
                var = None
                if self.peek().kind == "id" and self.peek().text not in ("and", "or"):
                    var = self.next().text
                left = N("is", value=left, type=ty, var=var, negate=negate)
            elif op == "as":
                left = N("as", value=left, type=self.parse_type())
            else:
                right = self.parse_binary(prec if op == "??" else prec + 1)
                left = N("bin", op=op, l=left, r=right)
        return left

    def parse_unary(self) -> Node:
        tok = self.peek()
        if tok.kind == "op" and tok.text == "^":  # index-from-end: a[^1] is a[-1] in GDScript
            self.next()
            return N("un", op="-", v=self.parse_unary())
        if tok.kind == "op" and tok.text in ("-", "+", "!", "~"):
            self.next()
            return N("un", op=tok.text, v=self.parse_unary())
        if tok.kind == "op" and tok.text in ("++", "--"):
            self.next()
            return N("incr", op=tok.text, target=self.parse_unary(), prefix=True)
        if tok.kind == "op" and tok.text == "(":
            cast = self.try_cast()
            if cast:
                return cast
        return self.parse_postfix()

    def try_cast(self) -> Node | None:
        """Recognises `(Type)expr`. A cast needs a primitive/known type, or a type followed by an operand."""
        save = self.p
        self.next()  # (
        tok = self.peek()
        if tok.kind != "id":
            self.p = save
            return None
        try:
            ty = self.parse_type()
        except SyntaxError:
            self.p = save
            return None
        if not self.is_op(")"):
            self.p = save
            return None
        self.next()
        nxt = self.peek()
        operand = (nxt.kind in ("id", "num", "str", "istr", "chr") and nxt.text not in ("is", "as", "and", "or")) \
            or (nxt.kind == "op" and nxt.text in ("(", "!", "~", "-") and ty in set(PRIMS) | {"Vector2"})
        if (ty in PRIMS or ty in KNOWN_TYPES or ty[0].isupper()) and operand and not (nxt.kind == "op" and nxt.text == "-" and ty not in PRIMS):
            return N("cast", type=ty, v=self.parse_unary())
        self.p = save
        return None

    def parse_prop_pattern(self, value: Node, ty: str | None, negate: bool) -> Node:
        """Parses `{ Prop: pattern, ... } [designation]` after `value is [Type]`."""
        self.expect("{")
        props = []
        while not self.is_op("}"):
            name = self.next().text
            self.expect(":")
            props.append((name, self.parse_binary(9)))
            if not self.accept(","):
                break
        self.expect("}")
        var = None
        if self.peek().kind == "id" and self.peek().text not in ("and", "or", "is", "as"):
            var = self.next().text
        return N("isprop", value=value, type=ty, props=props, var=var, negate=negate)

    def parse_pattern_term(self, negate: bool) -> tuple:
        """One constant or relational pattern term: returns (joiner, comparison operator, expression)."""
        if self.accept("not"):
            negate = True
        tok = self.peek()
        if tok.kind == "op" and tok.text in ("<", ">", "<=", ">="):
            self.next()
            return ("", tok.text, self.parse_binary(9))
        return ("", "!=" if negate else "==", self.parse_binary(9))

    def parse_switch_expr(self, subject: Node) -> Node:
        """Parses `subject switch { pattern => value, ... }` after the subject."""
        self.expect("switch")
        self.expect("{")
        arms = []
        while not self.is_op("}"):
            if self.is_id("_") and self.is_op("=>", 1):
                self.next()
                pat = None
            else:
                pat = self.parse_pattern()
            self.expect("=>")
            arms.append((pat, self.parse_expr()))
            if not self.accept(","):
                break
        self.expect("}")
        return N("switchexpr", subject=subject, arms=arms)

    def parse_postfix(self) -> Node:
        e = self.parse_primary()
        while True:
            if self.is_id("switch") and self.is_op("{", 1):
                e = self.parse_switch_expr(e)
                continue
            tok = self.peek()
            if tok.kind != "op":
                break
            if tok.text == ".":
                self.next()
                name = self.next().text
                targs = self.maybe_type_args()
                e = N("member", obj=e, name=name, targs=targs)
            elif tok.text == "?." :
                self.next()
                name = self.next().text
                e = N("member", obj=e, name=name, targs=None, safe=True)
            elif tok.text == "(":
                e = N("call", fn=e, args=self.parse_args())
            elif tok.text == "[":
                self.next()
                idx = self.parse_expr()
                self.expect("]")
                e = N("index", obj=e, idx=idx)
            elif tok.text in ("++", "--"):
                self.next()
                e = N("incr", op=tok.text, target=e, prefix=False)
            elif tok.text == "!" and not self.is_op("=", 1):
                self.next()  # null-forgiving
            else:
                break
        return e

    def maybe_type_args(self) -> list | None:
        """Parses `<T, U>` after a member name when it is a generic call like GetNode<Label>(...)."""
        if not self.is_op("<"):
            return None
        save = self.p
        try:
            self.next()
            args = [self.parse_type()]
            while self.accept(","):
                args.append(self.parse_type())
            self.expect(">")
            if self.is_op("(") or self.is_op("."):
                return args
        except SyntaxError:
            pass
        self.p = save
        return None

    def parse_args(self) -> list:
        """Parses `( ... )` call arguments, supporting `name: value`, `ref`, `out`."""
        self.expect("(")
        args = []
        while not self.is_op(")"):
            name = None
            if self.peek().kind == "id" and self.is_op(":", 1) and not self.is_op(":", 2):
                name = self.next().text
                self.next()
            if self.peek().kind == "id" and self.peek().text in ("ref", "out", "in"):
                self.next()
                if self.is_id("var") or self.peek().kind == "id" and self.peek(1).kind == "id":
                    self.parse_type()
            args.append((name, self.parse_expr()))
            if not self.accept(","):
                break
        self.expect(")")
        return args

    def parse_primary(self) -> Node:
        tok = self.next()
        if tok.kind == "num":
            return N("num", text=tok.text)
        if tok.kind == "str":
            return N("str", text=tok.text)
        if tok.kind == "chr":
            return N("str", text=bytes(tok.text, "utf-8").decode("unicode_escape") if "\\" in tok.text else tok.text)
        if tok.kind == "istr":
            parts = []
            for part in tok.parts:
                if isinstance(part, str):
                    parts.append(part)
                else:
                    sub = Parser(lex(part[0]))
                    parts.append((sub.parse_expr(), part[1]))
            return N("istr", parts=parts)
        if tok.kind == "op" and tok.text == "(":
            if self.lambda_ahead():
                self.p -= 1
                return self.parse_lambda()
            e = self.parse_expr()
            if self.is_op(","):  # tuple
                items = [e]
                while self.accept(","):
                    items.append(self.parse_expr())
                self.expect(")")
                return N("tuple", items=items)
            self.expect(")")
            return N("paren", v=e)
        if tok.kind == "id":
            word = tok.text
            if word in ("true", "false", "null", "this", "base"):
                return N("lit", text=word)
            if word in ("System", "Godot") and self.is_op(".") and self.peek(1).kind == "id":
                self.next()
                return self.parse_primary()
            if word == "new":
                return self.parse_new()
            if word == "typeof" or word == "nameof":
                self.expect("(")
                inner = self.parse_expr()
                self.expect(")")
                return N("nameof", v=inner)
            if word == "default":
                if self.is_op("("):
                    self.next()
                    ty = self.parse_type()
                    self.expect(")")
                    return N("lit", text="default:" + ty)
                return N("lit", text="default")
            if word == "delegate":
                raise SyntaxError(f"line {tok.line}: delegate expressions are not supported")
            if word in ("var", "int", "float") and False:
                pass
            # lambda `x => ...`
            if self.is_op("=>"):
                self.p -= 1
                return self.parse_lambda()
            # generic call Foo<T>(...)
            targs = self.maybe_type_args() if self.is_op("<") else None
            node = N("id", name=word, targs=targs)
            # switch expression
            return node
        if tok.kind == "op" and tok.text == "{":
            items = []
            while not self.is_op("}"):
                items.append(self.parse_expr())
                if not self.accept(","):
                    break
            self.expect("}")
            return N("array", items=items, elem=None)
        raise SyntaxError(f"line {tok.line}: unexpected token {tok.text!r}")

    def lambda_ahead(self) -> bool:
        """True when the `(` just consumed starts a lambda parameter list."""
        depth, i = 1, self.p
        while depth:
            tok = self.t[i]
            if tok.kind == "op" and tok.text == "(":
                depth += 1
            elif tok.kind == "op" and tok.text == ")":
                depth -= 1
            elif tok.kind == "eof":
                return False
            i += 1
        while self.t[i].kind in ("cmt", "doc"):
            i += 1
        return self.t[i].kind == "op" and self.t[i].text == "=>"

    def parse_lambda(self) -> Node:
        """Parses `() => expr`, `x => expr`, `(a, b) => { ... }`."""
        params = []
        if self.accept("("):
            while not self.is_op(")"):
                if self.peek(1).kind == "id" and self.peek().kind == "id":
                    self.next()
                params.append(self.next().text)
                if not self.accept(","):
                    break
            self.expect(")")
        else:
            params.append(self.next().text)
        self.expect("=>")
        if self.is_op("{"):
            body = self.parse_block()
            return N("lambda", params=params, block=body, expr=None)
        return N("lambda", params=params, block=None, expr=self.parse_expr())

    def parse_new(self) -> Node:
        """Parses the rest of a `new ...` expression."""
        if self.is_op("("):  # target-typed new(...)
            return N("new", type=None, args=self.parse_args(), init=None)
        if self.is_op("["):  # new[] { ... }
            self.next()
            self.expect("]")
            return self.parse_array_init(None)
        ty = self.parse_type_for_new()
        if self.is_op("["):
            self.next()
            if self.is_op("]"):
                self.next()
                return self.parse_array_init(ty)
            size = self.parse_expr()
            self.expect("]")
            return N("newarray", type=ty, size=size)
        args = self.parse_args() if self.is_op("(") else []
        init = None
        if self.is_op("{"):
            init = self.parse_object_init()
        return N("new", type=ty, args=args, init=init)

    def parse_type_for_new(self) -> str:
        tok = self.next()
        name = tok.text
        while self.is_op(".") and self.peek(1).kind == "id":
            self.next()
            name += "." + self.next().text
        if self.is_op("<"):
            self.next()
            args = [self.parse_type()]
            while self.accept(","):
                args.append(self.parse_type())
            self.expect(">")
            name += "<" + ",".join(args) + ">"
        if self.is_op("?") and self.is_op("[", 1):
            self.next()
        return name

    def parse_array_init(self, elem: str | None) -> Node:
        self.expect("{")
        items = []
        while not self.is_op("}"):
            item = self.parse_expr()
            if elem and item.k == "new" and item["type"] is None:
                item.a["type"] = elem.rstrip("?")  # target-typed new(...) takes the array's element type
            items.append(item)
            if not self.accept(","):
                break
        self.expect("}")
        return N("array", items=items, elem=elem)

    def parse_object_init(self) -> list:
        """Parses `{ A = 1, B = 2 }`, or a collection initializer `{ a, b }` (items without names)."""
        self.expect("{")
        items = []
        while not self.is_op("}"):
            if self.peek().kind == "id" and self.is_op("=", 1) and not self.is_op("=", 2):
                name = self.next().text
                self.next()
                items.append((name, self.parse_expr()))
            else:
                items.append((None, self.parse_expr()))
            if not self.accept(","):
                break
        self.expect("}")
        return items

    # -- statements --
    def parse_block(self) -> list:
        """Parses `{ statements }` into a list of statement nodes (comments become nodes)."""
        self.expect("{")
        stmts = []
        while True:
            for c in self.take_comments():
                stmts.append(N("comment", text=c.text, doc=c.kind == "doc"))
            if self.is_op("}"):
                break
            stmts.extend(self.parse_statement())
        self.expect("}")
        return stmts

    def parse_body(self) -> list:
        """A statement or a block used as the body of if/for/while."""
        if self.is_op("{"):
            return self.parse_block()
        return self.parse_statement()

    def parse_statement(self) -> list:
        tok = self.peek()
        if tok.kind == "op" and tok.text == "{":
            return [N("block", body=self.parse_block())]
        if tok.kind == "op" and tok.text == ";":
            self.next()
            return []
        if tok.kind == "id":
            w = tok.text
            if w == "if":
                return [self.parse_if()]
            if w == "for":
                return [self.parse_for()]
            if w == "foreach":
                self.next()
                self.expect("(")
                if self.is_id("var"):
                    self.next()
                else:
                    self.parse_type()
                name = self.next().text
                self.expect("in")
                seq = self.parse_expr()
                self.expect(")")
                return [N("foreach", name=name, seq=seq, body=self.parse_body())]
            if w == "while":
                self.next()
                self.expect("(")
                cond = self.parse_expr()
                self.expect(")")
                return [N("while", cond=cond, body=self.parse_body())]
            if w == "do":
                self.next()
                body = self.parse_body()
                self.expect("while")
                self.expect("(")
                cond = self.parse_expr()
                self.expect(")")
                self.accept(";")
                return [N("dowhile", cond=cond, body=body)]
            if w == "return":
                self.next()
                val = None if self.is_op(";") else self.parse_expr()
                self.expect(";")
                return [N("return", v=val)]
            if w in ("break", "continue"):
                self.next()
                self.expect(";")
                return [N(w)]
            if w == "switch":
                return [self.parse_switch_stmt()]
            if w in ("using", "lock") and self.is_op("(", 1):
                self.next()
                self.expect("(")
                self.parse_expr()
                self.expect(")")
                return self.parse_body()
            if w == "try":
                raise SyntaxError(f"line {tok.line}: try/catch is not supported")
            if w == "throw":
                self.next()
                self.parse_expr()
                self.expect(";")
                return [N("todo", text="throw")]
            if w in ("const",):
                self.next()
        # local declaration?
        save = self.p
        decl = self.try_declaration()
        if decl is not None:
            return decl
        self.p = save
        e = self.parse_expr()
        self.expect(";")
        return [N("expr", v=e)]

    def try_declaration(self) -> list | None:
        """Parses `Type name = expr, name2 = expr;` when it starts here."""
        tok = self.peek()
        if tok.kind != "id" or tok.text in ("return", "new", "this", "base", "await"):
            return None
        save = self.p
        ty = None
        try:
            ty = self.parse_type()
        except SyntaxError:
            self.p = save
            return None
        if self.peek().kind != "id" or self.peek().text in ("is", "as", "in") or self.is_op("(", 1) \
                and self.peek(1).kind == "op" and False:
            self.p = save
            return None
        nxt1 = self.peek(1)
        if not (nxt1.kind == "op" and nxt1.text in ("=", ";", ",")):
            self.p = save
            return None
        decls = []
        while True:
            name = self.next().text
            init = None
            if self.accept("="):
                init = self.parse_array_init(ty[:-2] if ty.endswith("[]") else None) if self.is_op("{") else self.parse_expr()
            decls.append(N("local", type=ty, name=name, init=init))
            if not self.accept(","):
                break
        self.expect(";")
        return decls

    def parse_if(self) -> Node:
        self.expect("if")
        self.expect("(")
        cond = self.parse_expr()
        self.expect(")")
        then = self.parse_body()
        els = None
        self.take_comments_before_else()
        if self.is_id("else"):
            self.next()
            els = self.parse_body()
        return N("if", cond=cond, then=then, els=els)

    def take_comments_before_else(self) -> None:
        """Skips comments that sit between a closing brace and `else` (they are dropped)."""
        i = self.p
        while self.t[i].kind in ("cmt", "doc"):
            i += 1
        if self.t[i].kind == "id" and self.t[i].text == "else":
            self.p = i

    def parse_for(self) -> Node:
        self.expect("for")
        self.expect("(")
        init = []
        if not self.is_op(";"):
            decl = self.try_declaration_no_semi()
            init = decl
        self.expect(";")
        cond = None if self.is_op(";") else self.parse_expr()
        self.expect(";")
        step = []
        while not self.is_op(")"):
            step.append(self.parse_expr())
            if not self.accept(","):
                break
        self.expect(")")
        return N("for", init=init, cond=cond, step=step, body=self.parse_body())

    def try_declaration_no_semi(self) -> list:
        save = self.p
        try:
            ty = self.parse_type()
            if self.peek().kind == "id" and self.is_op("=", 1):
                out = []
                while True:
                    name = self.next().text
                    self.expect("=")
                    out.append(N("local", type=ty, name=name, init=self.parse_expr()))
                    if not self.accept(","):
                        break
                return out
        except SyntaxError:
            pass
        self.p = save
        out = [N("expr", v=self.parse_expr())]
        while self.accept(","):
            out.append(N("expr", v=self.parse_expr()))
        return out

    def parse_switch_stmt(self) -> Node:
        self.expect("switch")
        self.expect("(")
        subject = self.parse_expr()
        self.expect(")")
        self.expect("{")
        cases = []
        while not self.is_op("}"):
            self.take_comments()
            labels = []
            while self.is_id("case") or self.is_id("default"):
                if self.accept("default"):
                    labels.append(None)
                else:
                    self.next()
                    labels.append(self.parse_pattern())
                self.expect(":")
            body = []
            while not (self.is_id("case") or self.is_id("default") or self.is_op("}")):
                for c in self.take_comments():
                    body.append(N("comment", text=c.text, doc=False))
                if self.is_id("case") or self.is_id("default") or self.is_op("}"):
                    break
                body.extend(self.parse_statement())
            if body and body[-1].k in ("break",):
                body.pop()
            cases.append((labels, body))
        self.expect("}")
        return N("switch", subject=subject, cases=cases)

    def parse_pattern(self) -> Node:
        """Parses a constant pattern, with `or` alternatives, as an expression."""
        first = self.parse_binary(9)
        alts = [first]
        while self.is_id("or"):
            self.next()
            alts.append(self.parse_binary(9))
        return N("pattern", alts=alts)

    # -- members --
    def parse_class(self) -> Node:
        """Parses the file's single class (usings/namespaces/attributes are skipped)."""
        pending_attrs = []
        while self.peek().kind != "eof":
            tok = self.peek()
            if tok.kind == "id" and tok.text == "using":
                while not self.is_op(";"):
                    self.next()
                self.next()
            elif tok.kind == "id" and tok.text == "namespace":
                self.next()
                while not self.is_op(";") and not self.is_op("{"):
                    self.next()
                self.accept(";")
                self.accept("{")
            elif tok.kind == "op" and tok.text == "[":
                pending_attrs.append(self.parse_attribute())
            else:
                break
        docs = self.take_comments()
        while self.is_op("["):
            self.parse_attribute()
        mods = self.parse_modifiers()
        kind = self.next().text
        if kind not in ("class", "struct"):
            raise SyntaxError(f"class expected, found {kind}")
        name = self.next().text
        base = None
        if self.accept(":"):
            base = self.parse_type()
            while self.accept(","):
                self.parse_type()
        self.expect("{")
        members = self.parse_members()
        self.expect("}")
        return N("class", name=name, base=base, members=members, docs=[d.text for d in docs if d.kind == "doc"])

    def parse_attribute(self) -> str:
        self.expect("[")
        text = ""
        depth = 1
        while depth:
            tok = self.next()
            if tok.text == "[" and tok.kind == "op":
                depth += 1
            elif tok.text == "]" and tok.kind == "op":
                depth -= 1
                if not depth:
                    break
            text += tok.text
        return text

    def parse_modifiers(self) -> set:
        mods = set()
        while self.peek().kind == "id" and self.peek().text in MODIFIERS:
            mods.add(self.next().text)
        return mods

    def parse_members(self) -> list:
        members = []
        while not self.is_op("}"):
            comments = self.take_comments()
            if self.is_op("}"):
                for c in comments:
                    members.append(N("comment", text=c.text, doc=c.kind == "doc"))
                break
            docs = [c.text for c in comments if c.kind == "doc"]
            plain = [c.text for c in comments if c.kind == "cmt"]
            for text in plain:
                members.append(N("comment", text=text, doc=False))
            attrs = []
            while self.is_op("["):
                attrs.append(self.parse_attribute())
            mods = self.parse_modifiers()
            members.extend(self.parse_member(mods, attrs, docs))
        return members

    def parse_member(self, mods: set, attrs: list, docs: list) -> list:
        tok = self.peek()
        if tok.kind == "id" and tok.text in ("class", "struct", "enum", "interface"):
            raise SyntaxError(f"line {tok.line}: nested {tok.text} is not supported")
        if tok.kind == "id" and tok.text == "delegate":
            self.next()
            self.parse_type()
            name = self.next().text
            params = self.parse_params()
            self.accept(";")
            return [N("signal", name=name, params=params, docs=docs)]
        # constructor: Name(
        if tok.kind == "id" and self.is_op("(", 1):
            raise SyntaxError(f"line {tok.line}: constructors are not supported")
        ty = self.parse_type()
        name = self.next().text
        if self.is_op("("):
            params = self.parse_params()
            if self.is_op("=>"):
                self.next()
                body = [N("return", v=self.parse_expr())]
                self.expect(";")
            else:
                body = self.parse_block()
            return [N("method", name=name, ret=ty, params=params, body=body, mods=mods, docs=docs, attrs=attrs)]
        if self.is_op("{"):  # property
            self.next()
            has_set = False
            custom = False
            while not self.is_op("}"):
                word = self.next().text
                if word == "set" or word == "init":
                    has_set = True
                if self.is_op("{") or self.is_op("=>"):
                    custom = True
                    raise SyntaxError(f"line {tok.line}: property with accessor body {name} is not supported")
                self.accept(";")
            self.expect("}")
            init = None
            if self.accept("="):
                init = self.parse_expr()
                self.expect(";")
            return [N("field", type=ty, name=name, init=init, mods=mods, docs=docs, attrs=attrs, prop=True)]
        if self.is_op("=>"):  # expression-bodied property
            self.next()
            value = self.parse_expr()
            self.expect(";")
            return [N("method", name=name, ret=ty, params=[], body=[N("return", v=value)], mods=mods, docs=docs,
                      attrs=attrs, prop=True)]
        # field(s)
        out = []
        while True:
            init = None
            if self.accept("="):
                init = self.parse_array_init(ty[:-2] if ty.endswith("[]") else None) if self.is_op("{") else self.parse_expr()
            out.append(N("field", type=ty, name=name, init=init, mods=mods, docs=docs, attrs=attrs, prop=False))
            if self.accept(","):
                name = self.next().text
                continue
            break
        self.expect(";")
        return out

    def parse_params(self) -> list:
        self.expect("(")
        params = []
        while not self.is_op(")"):
            while self.is_op("["):
                self.parse_attribute()
            while self.peek().kind == "id" and self.peek().text in ("this", "ref", "out", "in", "params"):
                self.next()
            ty = self.parse_type()
            name = self.next().text
            default = self.parse_expr() if self.accept("=") else None
            params.append((ty, name, default))
            if not self.accept(","):
                break
        self.expect(")")
        return params


# --------------------------------------------------------------------------------------------
# Emitter
# --------------------------------------------------------------------------------------------

# Expression precedence of emitted GDScript (higher binds tighter) for parenthesisation.
P_TERN, P_OR, P_AND, P_NOT, P_CMP, P_BOR, P_BXOR, P_BAND, P_SHIFT, P_ADD, P_MUL, P_UNARY, P_ATOM = range(1, 14)


def gd_type(cs: str | None) -> str | None:
    """Maps a C# type name to a GDScript type annotation (None when unknown / not worth annotating)."""
    if cs is None:
        return None
    cs = cs.rstrip("?")
    if cs in PRIMS:
        return PRIMS[cs]
    if cs in ("Vector2[]",):
        return "PackedVector2Array"
    if cs in ("Color[]",):
        return "PackedColorArray"
    if cs.endswith("[]"):
        inner = gd_type(cs[:-2])
        return f"Array[{inner}]" if inner and inner not in ("Variant",) else "Array"
    m = re.match(r"(?:List|IList|IEnumerable|IReadOnlyList)<(.+)>$", cs)
    if m:
        inner = gd_type(m.group(1))
        return f"Array[{inner}]" if inner and "Array[" not in inner and "Dictionary" not in inner else "Array"
    if cs.startswith(("Dictionary<", "Godot.Collections.Dictionary")):
        return "Dictionary"
    if cs.startswith("Godot.Collections.Array"):
        return "Array"
    if cs.startswith(("Func<", "Action", "System.Func", "System.Action")):
        return "Callable"
    if cs.startswith("Godot."):
        cs = cs[6:]
    if cs.endswith("Enum") and "." in cs:
        cs = cs[:-4]
    return cs


class Scope:
    """Variable types for the current method (names to GDScript types)."""

    def __init__(self, parent: "Scope | None" = None):
        self.vars: dict[str, str | None] = {}
        self.parent = parent

    def get(self, name: str):
        s = self
        while s:
            if name in s.vars:
                return s.vars[name]
            s = s.parent
        return "?"

    def set(self, name: str, ty: str | None) -> None:
        self.vars[name] = ty


class Emitter:
    """Turns the parsed class into GDScript text."""

    def __init__(self, cls: Node, prop_methods: set, source_name: str):
        self.cls = cls
        self.prop_methods = prop_methods  # property names that become methods
        self.source_name = source_name
        self.lines: list[str] = []
        self.ind = 0
        self.fields: dict[str, tuple[str, str | None]] = {}  # C# name -> (gd name, gd type)
        self.methods: dict[str, tuple[str, str | None]] = {}
        self.scope = Scope()
        self.lambda_n = 0
        self.todo = 0
        self.pending: list[str] = []  # statements hoisted before the current one
        self.cur_field_type: str | None = None
        self.node_n = 0
        self.aliases: dict[str, str] = {}  # pattern variables used outside an `if` stand for their value

    # -- output helpers --
    def w(self, text: str = "") -> None:
        self.lines.append(("\t" * self.ind + text) if text else "")

    def todo_line(self, what: str) -> str:
        self.todo += 1
        return f"null  # TODO(cs2gd): {what}"

    # -- class --
    def emit(self) -> str:
        c = self.cls
        for m in c["members"]:
            if m.k == "field":
                gd = self.field_name(m)
                self.fields[m["name"]] = (gd, gd_type(m["type"]))
            elif m.k == "method":
                gd = self.method_name(m)
                self.methods[m["name"]] = (gd, gd_type(m["ret"]))
        self.w(f"## Generated by tools/convert/cs2gd.py from {self.source_name}; review before relying on it.")
        self.w('@warning_ignore_start("integer_division")')
        base = c["base"] or "Node"
        base = {"Godot.Control": "Control"}.get(base, base)
        self.w(f"class_name {c['name']}")
        self.w(f"extends {base}")
        for d in c["docs"]:
            self.w(f"## {strip_xml(d)}") if strip_xml(d) else None
        self.w()
        for m in c["members"]:
            self.emit_member(m)
        while self.lines and self.lines[-1] == "":
            self.lines.pop()
        return "\n".join(self.lines) + "\n"

    def field_name(self, m: Node) -> str:
        n = m["name"]
        mods = m["mods"]
        self.cur_field_type = m["type"]
        if "const" in mods or ("static" in mods and "readonly" in mods and self.is_const_init(m["init"])):
            return upper_snake(n.lstrip("_"))
        return snake(n) if not n.startswith("_") else "_" + snake(n[1:])

    def method_name(self, m: Node) -> str:
        n = m["name"]
        if n in OVERRIDES:
            return OVERRIDES[n]
        if n.startswith("_"):
            return "_" + snake(n[1:])
        # C# members are private unless marked public/protected/internal; GDScript's convention is a leading underscore.
        private = not (m["mods"] & {"public", "protected", "internal"})
        return ("_" if private else "") + snake(n)

    def is_const_init(self, e: Node | None) -> bool:
        """True when the initializer is made only of literals and value-type constructors."""
        if e is None:
            return False
        if e.k in ("num", "str", "lit"):
            return True
        if e.k == "new":
            ty = e["type"] or self.cur_field_type
            return ty in ("Color", "Vector2", "Rect2", "Vector3", "Vector2I") and all(self.is_const_init(a) for _, a in e["args"])
        if e.k == "un":
            return self.is_const_init(e["v"])
        if e.k == "bin":
            return self.is_const_init(e["l"]) and self.is_const_init(e["r"])
        if e.k == "paren":
            return self.is_const_init(e["v"])
        return False

    def emit_docs(self, docs: list) -> None:
        text = " ".join(strip_xml(d) for d in docs if strip_xml(d))
        if text:
            for line in wrap(text, 96):
                self.w(f"## {line}")

    def emit_member(self, m: Node) -> None:
        if m.k == "comment":
            self.w(("## " if m["doc"] else "# ") + m["text"])
            return
        if m.k == "signal":
            params = ", ".join(f"{snake(n)}: {gd_type(t)}" if gd_type(t) else snake(n) for t, n, _ in m["params"])
            name = re.sub(r"EventHandler$", "", m["name"])
            self.w(f"signal {snake(name)}({params})" if params else f"signal {snake(name)}")
            return
        if m.k == "field":
            self.emit_field(m)
            return
        if m.k == "method":
            self.emit_method(m)

    def emit_field(self, m: Node) -> None:
        gd, ty = self.fields[m["name"]]
        if m["init"] is not None and m["init"].k == "newarray":
            ty = "Array"  # range().map() builds an untyped Array, so the variable cannot be Array[T]
        mods = m["mods"]
        self.emit_docs(m["docs"])
        init = m["init"]
        sc = Scope()
        if gd.isupper() or (gd.replace("_", "").isupper() and gd == gd.upper()):
            text = self.expr(init, ty_hint=m["type"]) if init is not None else "null"
            self.w(f"const {gd} := {text}")
            return
        export = any(a.startswith("Export") for a in m["attrs"])
        prefix = "@export " if export else ""
        if m["name"] == "Seconds" or m["prop"]:
            pass
        text = None
        if init is not None:
            text = self.expr(init, ty_hint=m["type"])
        if "static" in mods:
            prefix += "static "
        if ty and ty != "Variant":
            if text is None:
                default = {"int": "0", "float": "0.0", "bool": "false", "String": '""'}.get(ty)
                self.w(f"{prefix}var {gd}: {ty}" + (f" = {default}" if default else ""))
            else:
                self.w(f"{prefix}var {gd}: {ty} = {text}")
        else:
            self.w(f"{prefix}var {gd}" + (f" = {text}" if text else ""))

    def emit_method(self, m: Node) -> None:
        gd, ret = self.methods[m["name"]]
        if self.lines and self.lines[-1] != "":
            self.w()
        self.emit_docs(m["docs"])
        self.scope = Scope()
        params = []
        for ty, name, default in m["params"]:
            t = gd_type(ty)
            if ty == "double":
                t = "float"
            self.scope.set(name, t)
            piece = snake(name) + (f": {t}" if t and t != "Variant" else "")
            if default is not None:
                piece += " = " + self.expr(default, ty_hint=ty)
            params.append(piece)
        sig = f"func {gd}({', '.join(params)})"
        if ret and ret != "void":
            sig += f" -> {ret}"
        else:
            sig += " -> void"
        if "static" in m["mods"]:
            sig = "static " + sig
        self.w(sig + ":")
        self.ind += 1
        n_before = len(self.lines)
        self.emit_block(m["body"])
        if len(self.lines) == n_before:
            self.w("pass")
        self.ind -= 1
        self.w()
        self.w()

    # -- statements --
    def emit_block(self, stmts: list) -> None:
        for s in stmts:
            self.emit_stmt(s)

    def body(self, stmts: list) -> None:
        """Emits an indented body, adding `pass` when it ends up empty."""
        self.ind += 1
        before = len(self.lines)
        saved = self.scope
        self.scope = Scope(saved)
        self.emit_block(stmts)
        self.scope = saved
        if len(self.lines) == before:
            self.w("pass")
        self.ind -= 1

    def flush_pending(self) -> None:
        for line in self.pending:
            self.w(line)
        self.pending = []

    def emit_stmt(self, s: Node) -> None:
        k = s.k
        if k == "comment":
            self.w(("## " if s["doc"] else "# ") + s["text"])
        elif k == "local":
            self.emit_local(s)
        elif k == "expr":
            self.emit_expr_stmt(s["v"])
        elif k == "return":
            if s["v"] is None:
                self.w("return")
            else:
                text = self.expr(s["v"])
                self.flush_pending()
                self.w(f"return {text}")
        elif k == "if":
            self.emit_if(s, "if")
        elif k == "for":
            self.emit_for(s)
        elif k == "foreach":
            seq = self.expr(s["seq"])
            self.flush_pending()
            self.w(f"for {snake(s['name'])} in {seq}:")
            self.scope.set(s["name"], None)
            self.body(s["body"])
        elif k == "while":
            cond = self.expr(s["cond"])
            self.flush_pending()
            self.w(f"while {cond}:")
            self.body(s["body"])
        elif k == "dowhile":
            self.w("while true:")
            self.ind += 1
            self.emit_block(s["body"])
            self.w(f"if not ({self.expr(s['cond'])}):")
            self.w("\tbreak")
            self.ind -= 1
        elif k in ("break", "continue"):
            self.w(k)
        elif k == "block":
            self.emit_block(s["body"])
        elif k == "switch":
            self.emit_switch(s)
        elif k == "todo":
            self.w(f"pass  # TODO(cs2gd): {s['text']}")
            self.todo += 1
        else:
            self.w(f"pass  # TODO(cs2gd): statement {k}")
            self.todo += 1

    def emit_local(self, s: Node) -> None:
        name = snake(s["name"])
        ty = s["type"]
        init = s["init"]
        if init is not None and init.k == "lambda" and init.get("block") is not None:
            self.emit_block_lambda(name, init)
            self.scope.set(s["name"], "Callable")
            return
        if init is not None and init.k == "new" and init["init"] and all(n is not None for n, _ in init["init"]) \
                and (init["type"] or ty) not in ("Vector2", "Vector3", "Rect2", "Color") \
                and not (init["type"] or ty or "").startswith(("List", "Dictionary", "Godot.Collections")):
            nty = init["type"] or ty
            self.scope.set(s["name"], gd_type(nty) if ty == "var" else gd_type(ty))
            plain = N("new", type=init["type"], args=init["args"], init=None)
            text = self.new(plain, ty if ty != "var" else None)
            self.flush_pending()
            self.w(f"var {name} := {text}" if ty == "var" else f"var {name}: {gd_type(ty)} = {text}")
            for line in self.init_lines(name, init):
                self.w(line)
            return
        if ty == "var":
            text = self.expr(init) if init is not None else "null"
            inferred = self.infer(init) if init is not None else None
            self.scope.set(s["name"], inferred)
            self.flush_pending()
            if inferred in ("Variant", None) or inferred == "?":
                self.w(f"var {name} = {text}")
            else:
                self.w(f"var {name} := {text}")
            return
        gty = gd_type(ty)
        if init is not None and init.k == "newarray":
            gty = "Array"
        if init is not None and init.k == "new" and init["init"] and all(n is not None for n, _ in init["init"]) \
                and (init["type"] or ty) not in ("Vector2", "Vector3", "Rect2", "Color"):
            nty = init["type"] or ty
            self.scope.set(s["name"], gd_type(nty) if ty == "var" else gty)
            plain = N("new", type=init["type"], args=init["args"], init=None)
            text = self.new(plain, ty if ty != "var" else None)
            self.flush_pending()
            self.w(f"var {name} := {text}" if ty == "var" else f"var {name}: {gty} = {text}")
            for line in self.init_lines(name, init):
                self.w(line)
            return
        self.scope.set(s["name"], gty)
        text = self.expr(init, ty_hint=ty) if init is not None else None
        self.flush_pending()
        if text is None:
            default = {"int": "0", "float": "0.0", "bool": "false", "String": '""'}.get(gty or "")
            self.w(f"var {name}: {gty}" + (f" = {default}" if default else "") if gty else f"var {name}")
        elif gty and gty != "Variant":
            self.w(f"var {name}: {gty} = {text}")
        else:
            self.w(f"var {name} = {text}")

    def emit_block_lambda(self, name: str, lam: Node) -> None:
        params = ", ".join(snake(p) for p in lam["params"])
        self.w(f"var {name} := func({params}) -> void:")
        self.body(lam["block"])

    def safe_root(self, e: Node) -> Node | None:
        """The innermost `?.` member of a call chain such as `a?.B(...)`, or None."""
        n = e
        while n is not None and n.k in ("call", "member"):
            if n.k == "member" and n.get("safe"):
                return n
            n = n["fn"] if n.k == "call" else n["obj"]
        return None

    def emit_expr_stmt(self, e: Node) -> None:
        root = self.safe_root(e) if e.k == "call" else None
        if root is not None and not (e["fn"].k == "member" and e["fn"]["name"] == "ObserveInput"):
            obj = root["obj"]
            guard = self.expr(obj)
            if obj.k not in ("id", "member") or "(" in guard:
                self.node_n += 1
                tmp = f"_n{self.node_n}"
                self.flush_pending()
                self.w(f"var {tmp} = {guard}")
                guard = tmp
                root.a["obj"] = N("raw", text=tmp)
            root.a["safe"] = False
            self.w(f"if {guard} != null:")
            self.ind += 1
            self.emit_expr_stmt(e)
            self.ind -= 1
            return
        if e.k == "assign":
            self.emit_assign(e)
            return
        if e.k == "incr":
            t = self.expr(e["target"])
            self.flush_pending()
            self.w(f"{t} {'+=' if e['op'] == '++' else '-='} 1")
            return
        if e.k == "call" and e["fn"].k == "member" and e["fn"]["name"] in ("RemoveAt",):
            pass
        text = self.expr(e)
        self.flush_pending()
        self.w(text)

    def emit_assign(self, e: Node) -> None:
        target, op, value = e["target"], e["op"], e["value"]
        # event hookup: btn.Pressed += handler;
        if op in ("+=", "-=") and target.k in ("member", "id") and (self.is_signal_target(target) or value.k == "lambda"
                                                                    or (value.k == "id" and value["name"] in self.methods)):
            sig = snake(target["name"])
            obj = self.expr(target["obj"]) if target.k == "member" else "self"
            if value.k == "lambda":
                handler = self.lambda_text(value)
            else:
                handler = self.callable_of(value)
            self.flush_pending()
            self.w(f"{obj}.{sig}.{'connect' if op == '+=' else 'disconnect'}({handler})")
            return
        if op == "=" and value.k == "assign":
            self.emit_assign(value)  # `a = b = x`: assign the inner target first, then copy it
            value = value["target"]
        t = self.expr(target)
        if op == "=" and value.k == "new" and value["init"] and all(n is not None for n, _ in value["init"]) \
                and (value["type"] or "") not in ("Vector2", "Vector3", "Rect2", "Color"):
            plain = N("new", type=value["type"], args=value["args"], init=None)
            text = self.new(plain, None)
            self.flush_pending()
            self.w(f"{t} = {text}")
            for line in self.init_lines(t, value):
                self.w(line)
            return
        if op == "??=":
            v = self.expr(value)
            self.flush_pending()
            self.w(f"if {t} == null:")
            self.w(f"\t{t} = {v}")
            return
        v = self.expr(value, ty_hint=self.type_of_target(target))
        self.flush_pending()
        if op in ("|=", "&=") and self.infer(target) == "bool":
            self.w(f"{t} = {t} {'or' if op == '|=' else 'and'} ({v})")
            return
        if op in ("/=", "%=") and self.infer(target) == "float" and op == "%=":
            self.w(f"{t} = fmod({t}, {v})")
        else:
            self.w(f"{t} {op} {v}")

    def is_signal_target(self, target: Node) -> bool:
        """`x.Pressed += ...`: member names that are signals on Godot nodes."""
        return target["name"] in ("TreeExiting", "TreeEntered", "TreeExited", "Ready", "Hidden", "Draw", "ChildEnteredTree",
                                  "Pressed", "Toggled", "FocusEntered", "FocusExited", "Finished", "Timeout",
                                  "ItemSelected", "ValueChanged", "TextChanged", "Confirmed", "Canceled", "Closed",
                                  "LineCompleted", "AdvanceRequested", "AnimationFinished", "MouseEntered",
                                  "MouseExited", "Resized", "VisibilityChanged", "TreeExited", "Skipped", "Completed")

    def type_of_target(self, target: Node) -> str | None:
        if target.k == "id" and target["name"] in self.fields:
            return None
        return None

    def callable_of(self, e: Node) -> str:
        """A method group used as a handler: `OnPressed` -> `on_pressed` (a Callable)."""
        if e.k == "id":
            return self.name_of(e["name"])
        if e.k == "member":
            return self.expr(e)
        return self.expr(e)

    def emit_if(self, s: Node, word: str) -> None:
        patterns = []
        cond = self.cond_expr(s["cond"], patterns)
        for decl in patterns:
            self.w(decl)
        self.flush_pending()
        self.w(f"{word} {cond}:")
        self.body(s["then"])
        els = s["els"]
        if els:
            if len(els) == 1 and els[0].k == "if":
                self.emit_if_chain(els[0])
            else:
                self.w("else:")
                self.body(els)

    def emit_if_chain(self, s: Node) -> None:
        patterns: list[str] = []
        cond = self.cond_expr(s["cond"], patterns)
        if patterns:
            self.w("else:")
            self.ind += 1
            for decl in patterns:
                self.w(decl)
            self.w(f"if {cond}:")
            self.body(s["then"])
            if s["els"]:
                if len(s["els"]) == 1 and s["els"][0].k == "if":
                    self.emit_if_chain(s["els"][0])
                else:
                    self.w("else:")
                    self.body(s["els"])
            self.ind -= 1
            return
        self.flush_pending()
        self.w(f"elif {cond}:")
        self.body(s["then"])
        if s["els"]:
            if len(s["els"]) == 1 and s["els"][0].k == "if":
                self.emit_if_chain(s["els"][0])
            else:
                self.w("else:")
                self.body(s["els"])

    def cond_expr(self, e: Node, patterns: list) -> str:
        """Condition text; `x is T v` patterns are hoisted as `var v := x as T` lines before the if."""
        self.collect_patterns(e, patterns)
        return self.expr(e)

    def collect_patterns(self, e: Node, patterns: list) -> None:
        if e.k == "is" and e.get("var"):
            ty = gd_type(e["type"])
            val = self.expr(e["value"])
            patterns.append(f"var {snake(e['var'])} := {val} as {ty}")
            self.scope.set(e["var"], ty)
        for key in ("l", "r", "v", "value", "cond", "a", "b"):
            sub = e.a.get(key) if isinstance(e, Node) else None
            if isinstance(sub, Node):
                self.collect_patterns(sub, patterns)

    def emit_for(self, s: Node) -> None:
        init, cond, step, body = s["init"], s["cond"], s["step"], s["body"]
        # canonical counting loop: for (int i = a; i < b; i++)
        if len(init) == 1 and init[0].k == "local" and cond is not None and cond.k == "bin" and len(step) == 1:
            v = init[0]["name"]
            st = step[0]
            lc, op, rc = cond["l"], cond["op"], cond["r"]
            if lc.k == "id" and lc["name"] == v and op in ("<", "<=") and st.k == "incr" and st["op"] == "++" \
                    and st["target"].k == "id" and st["target"]["name"] == v and not self.modifies(body, v):
                start = self.expr(init[0]["init"])
                end = self.expr(rc)
                if op == "<=":
                    end = f"({end}) + 1"
                self.scope.set(v, "int")
                self.flush_pending()
                rng = f"range({end})" if start == "0" else f"range({start}, {end})"
                self.w(f"for {snake(v)} in {rng}:")
                self.body(body)
                return
        # general loop
        for node in init:
            self.emit_stmt(node)
        c = self.expr(cond) if cond is not None else "true"
        self.flush_pending()
        self.w(f"while {c}:")
        self.ind += 1
        saved = self.scope
        self.scope = Scope(saved)
        self.emit_block(body)
        for e in step:
            self.emit_expr_stmt(e)
        self.scope = saved
        self.ind -= 1

    def modifies(self, stmts: list, var: str) -> bool:
        """True when a loop body assigns to the loop variable (so it cannot become range())."""
        found = []

        def visit(n):
            if isinstance(n, Node):
                if n.k in ("assign", "incr") and n.a.get("target") is not None:
                    t = n["target"]
                    if t.k == "id" and t["name"] == var:
                        found.append(1)
                for val in n.a.values():
                    visit(val)
            elif isinstance(n, (list, tuple)):
                for x in n:
                    visit(x)

        visit(stmts)
        return bool(found)

    def emit_switch(self, s: Node) -> None:
        subj = self.expr(s["subject"])
        self.flush_pending()
        self.w(f"match {subj}:")
        self.ind += 1
        for labels, body in s["cases"]:
            pats = []
            for lab in labels:
                if lab is None:
                    pats.append("_")
                else:
                    pats.extend(self.expr(a) for a in lab["alts"])
            self.w(", ".join(pats) + ":")
            self.body(body)
        self.ind -= 1

    # -- expressions --
    def name_of(self, cs: str) -> str:
        """GDScript spelling of a bare identifier."""
        if cs in self.fields:
            return self.fields[cs][0]
        if cs in self.methods:
            return self.methods[cs][0]
        if cs in KNOWN_CLASSES and self.scope.get(cs) == "?" and cs not in self.methods:
            return cs
        return snake(cs) if cs[:1].islower() or cs.startswith("_") else cs if cs.isupper() else snake(cs)

    def infer(self, e: Node | None) -> str | None:
        """Best-effort static type of an expression ('int', 'float', 'bool', 'String', 'Vector2', ... or None)."""
        if e is None:
            return None
        k = e.k
        if k == "num":
            t = e["text"].lower()
            if t.startswith("0x"):
                return "int"
            return "float" if re.search(r"[.fdm]|e[+-]?\d", t) and not t.endswith(("u", "l")) else "int"
        if k == "str" or k == "istr":
            return "String"
        if k == "lit":
            return "bool" if e["text"] in ("true", "false") else None
        if k == "paren":
            return self.infer(e["v"])
        if k == "id":
            if e["name"] in self.fields:
                return self.fields[e["name"]][1]
            t = self.scope.get(e["name"])
            return None if t == "?" else t
        if k == "cast":
            return gd_type(e["type"])
        if k == "un":
            return "bool" if e["op"] == "!" else self.infer(e["v"])
        if k == "bin":
            op = e["op"]
            if op in ("==", "!=", "<", ">", "<=", ">=", "&&", "||"):
                return "bool"
            lt, rt = self.infer(e["l"]), self.infer(e["r"])
            if op == "+" and "String" in (lt, rt):
                return "String"
            for vt in ("Vector2", "Color", "Rect2", "Vector3"):
                if vt in (lt, rt):
                    return vt
            if "float" in (lt, rt):
                return "float"
            if lt == "int" and rt == "int":
                return "int"
            return None
        if k == "ternary":
            return self.infer(e["a"]) or self.infer(e["b"])
        if k == "switchexpr":
            for _, v in e["arms"]:
                t = self.infer(v)
                if t:
                    return t
            return None
        if k == "new":
            return gd_type(e["type"]) if e["type"] else None
        if k == "member":
            obj, name = e["obj"], e["name"]
            if name in ("X", "Y", "Z", "R", "G", "B", "A", "Width", "Height", "Length"):
                return "float" if name != "Count" else "int"
            if name in ("Count", "Length") or name.endswith("Count"):
                return "int"
            if obj.k == "id" and obj["name"] == "Mathf" and name in ("Pi", "Tau"):
                return "float"
            if name in self.fields:
                return self.fields[name][1]
            return None
        if k == "call":
            fn = e["fn"]
            if fn.k == "member" and fn["obj"].k == "id" and fn["obj"]["name"] in ("Mathf", "Math", "MathF"):
                n = fn["name"]
                if n in ("Min", "Max", "Abs", "Clamp", "PosMod", "Sign"):
                    types = [self.infer(a) for _, a in e["args"]]
                    return "int" if types and all(t == "int" for t in types) else "float"
                if n in ("FloorToInt", "CeilToInt", "RoundToInt"):
                    return "int"
                return "float"
            if fn.k == "id" and fn["name"] in self.methods:
                return self.methods[fn["name"]][1]
            if fn.k == "member" and fn["name"] in ("ToString",):
                return "String"
            return None
        if k == "index":
            return None
        return None

    def expr(self, e: Node | None, ty_hint: str | None = None) -> str:
        """Translates an expression to GDScript source text."""
        if e is None:
            return "null"
        text, _ = self.ex(e, ty_hint)
        return text

    def wrap_prec(self, e: Node, min_prec: int, ty_hint=None) -> str:
        text, prec = self.ex(e, ty_hint)
        return f"({text})" if prec < min_prec else text

    def ex(self, e: Node, ty_hint: str | None = None) -> tuple[str, int]:
        k = e.k
        if k == "num":
            text = self.number(e["text"])
            hint = (ty_hint or "").rstrip("?")
            if hint in ("double", "float", "decimal", "double[]", "float[]") and re.fullmatch(r"-?\d+", text):
                text += ".0"
            return text, P_ATOM
        if k == "str":
            return gd_string(e["text"]), P_ATOM
        if k == "lit":
            if e["text"].startswith("default"):
                ty = e["text"][8:] or ty_hint or ""
                zero = {"Vector2": "Vector2.ZERO", "Color": "Color()", "Rect2": "Rect2()", "int": "0", "float": "0.0",
                        "double": "0.0", "bool": "false", "string": '""', "Vector3": "Vector3.ZERO"}
                return zero.get(ty.rstrip("?"), "null"), P_ATOM
            return {"true": "true", "false": "false", "null": "null", "this": "self", "base": "super"}[e["text"]], P_ATOM
        if k == "paren":
            text, prec = self.ex(e["v"], ty_hint)
            return (f"({text})" if prec < P_ATOM else text), P_ATOM
        if k == "id":
            if e["name"] in self.aliases and self.scope.get(e["name"]) == "?":
                return self.aliases[e["name"]], P_ATOM
            return self.name_of(e["name"]), P_ATOM
        if k == "istr":
            return self.interp(e), P_MUL
        if k == "un":
            op = {"!": "not ", "-": "-", "+": "+", "~": "~"}[e["op"]]
            inner = self.wrap_prec(e["v"], P_UNARY)
            return f"{op}{inner}", (P_NOT if e["op"] == "!" else P_UNARY)
        if k == "bin":
            return self.binary(e)
        if k == "ternary":
            c = self.wrap_prec(e["cond"], P_OR)
            a = self.wrap_prec(e["a"], P_OR, ty_hint)
            b = self.wrap_prec(e["b"], P_TERN, ty_hint)
            return f"{a} if {c} else {b}", P_TERN
        if k == "cast":
            ty = gd_type(e["type"])
            inner = self.expr(e["v"])
            if ty in ("int", "float", "String", "bool"):
                fn = {"int": "int", "float": "float", "String": "str", "bool": "bool"}[ty]
                return f"{fn}({inner})", P_ATOM
            return f"{self.wrap_prec(e['v'], P_ATOM)} as {ty}", P_CMP
        if k == "isprop":
            subj = self.wrap_prec(e["value"], P_ATOM)
            ty = gd_type(e["type"]) if e["type"] else None
            cast = f"({subj} as {ty})" if ty else subj
            parts = [f"{subj} is {ty}" if ty else f"{subj} != null"]
            for name, val in e["props"]:
                acc = f"{cast}.{snake(name)}"
                v = self.expr(val)
                parts.append(acc if v == "true" else f"not {acc}" if v == "false" else f"{acc} == {v}")
            if e.get("var"):
                self.aliases[e["var"]] = cast
            text = " and ".join(parts)
            return (f"not ({text})" if e["negate"] else text), (P_NOT if e["negate"] else P_AND)
        if k == "ispat":
            subj = self.wrap_prec(e["value"], P_BOR)
            out = ""
            for joiner, op, val in e["terms"]:
                out += (f" {joiner} " if out else "") + f"{subj} {op} {self.expr(val)}"
            return out, P_OR
        if k == "as":
            return f"{self.wrap_prec(e['value'], P_ATOM)} as {gd_type(e['type'])}", P_CMP
        if k == "is":
            if e.get("var") and self.scope.get(e["var"]) == "?":
                self.aliases[e["var"]] = self.wrap_prec(e["value"], P_ATOM)
            inner = self.wrap_prec(e["value"], P_BOR)
            text = f"{inner} is {gd_type(e['type'])}"
            return (f"not ({text})" if e["negate"] else text), (P_NOT if e["negate"] else P_CMP)
        if k == "member":
            if e.get("safe") and e["obj"].k in ("id", "member"):
                obj = self.expr(e["obj"])
                plain = dict(e.a)
                plain["safe"] = False
                return f"({self.member(Node('member', plain))} if {obj} != null else null)", P_ATOM
            return self.member(e), P_ATOM
        if k == "index":
            return f"{self.wrap_prec(e['obj'], P_ATOM)}[{self.expr(e['idx'])}]", P_ATOM
        if k == "call":
            return self.call(e, ty_hint), P_ATOM
        if k == "new":
            return self.new(e, ty_hint), P_ATOM
        if k == "array":
            body = "[" + ", ".join(self.expr(i, ty_hint=(ty_hint or "")[:-2] if (ty_hint or "").endswith("[]") else None) for i in e["items"]) + "]"
            elem = (e["elem"] or "").rstrip("?")
            if elem == "Vector2" or (elem == "" and e["items"] and all(i.k == "new" and i["type"] == "Vector2" for i in e["items"])):
                return f"PackedVector2Array({body})", P_ATOM
            if elem == "Color":
                return f"PackedColorArray({body})", P_ATOM
            return body, P_ATOM
        if k == "newarray":
            zero = {"int": "0", "float": "0.0", "double": "0.0", "bool": "false", "string": '""',
                    "Vector2": "Vector2.ZERO", "Color": "Color()"}.get(e["type"].rstrip("?"), "null")
            return f"range({self.expr(e['size'])}).map(func(_i): return {zero})", P_ATOM
        if k == "switchexpr":
            subj = self.wrap_prec(e["subject"], P_ATOM)
            default = "null"
            parts = []
            for pat, val in e["arms"]:
                if pat is None:
                    default = self.wrap_prec(val, P_TERN, ty_hint)
                else:
                    cond = " or ".join(f"{subj} == {self.expr(a)}" for a in pat["alts"])
                    parts.append((cond, self.wrap_prec(val, P_OR, ty_hint)))
            text = default
            for cond, val in reversed(parts):
                text = f"{val} if {cond} else {text}"
            return text, P_TERN
        if k == "lambda":
            return self.lambda_text(e), P_ATOM
        if k == "tuple":
            return "[" + ", ".join(self.expr(i) for i in e["items"]) + "]", P_ATOM
        if k == "assign":
            return self.todo_line("assignment used as an expression"), P_ATOM
        if k == "incr":
            return self.todo_line("increment used as an expression"), P_ATOM
        if k == "nameof":
            inner = e["v"]
            return gd_string(inner["name"] if inner.k == "id" else inner["name"] if inner.k == "member" else "?"), P_ATOM
        return self.todo_line(f"expression {k}"), P_ATOM

    def number(self, text: str) -> str:
        t = text.replace("_", "")
        low = t.lower()
        if low.startswith("0x"):
            return t.rstrip("uUlL")
        if low[-1] in "fdm" and not low.startswith("0x"):
            t = t[:-1]
            if "." not in t and "e" not in t.lower():
                t += ".0"
        elif low[-1] in "ul":
            t = t.rstrip("uUlL")
        if t.startswith("."):
            t = "0" + t
        if t.endswith("."):
            t += "0"
        t = re.sub(r"\.(?=[eE])", ".0", t)
        return t

    def lambda_text(self, e: Node) -> str:
        params = ", ".join(snake(p) for p in e["params"])
        if e["block"] is None:
            return f"func({params}): return {self.expr(e['expr'])}"
        self.lambda_n += 1
        name = f"_lambda_{self.lambda_n}"
        saved_lines = self.lines
        self.lines = []
        saved_pending = self.pending
        self.pending = []
        self.emit_block_lambda(name, e)
        block = [ln[self.ind:] if ln.startswith("\t" * self.ind) else ln for ln in self.lines]
        self.lines = saved_lines
        self.pending = saved_pending + block
        return name

    def binary(self, e: Node) -> tuple[str, int]:
        op = e["op"]
        l, r = e["l"], e["r"]
        if op == "??":
            return f"{self.wrap_prec(l, P_OR)} if {self.wrap_prec(l, P_OR)} != null else {self.wrap_prec(r, P_TERN)}", P_TERN
        if op == "%":
            lt, rt = self.infer(l), self.infer(r)
            if "float" in (lt, rt):
                return f"fmod({self.expr(l)}, {self.expr(r)})", P_ATOM
        table = {"&&": ("and", P_AND), "||": ("or", P_OR), "==": ("==", P_CMP), "!=": ("!=", P_CMP), "<": ("<", P_CMP),
                 ">": (">", P_CMP), "<=": ("<=", P_CMP), ">=": (">=", P_CMP), "|": ("|", P_BOR), "^": ("^", P_BXOR),
                 "&": ("&", P_BAND), "<<": ("<<", P_SHIFT), ">>": (">>", P_SHIFT), "+": ("+", P_ADD), "-": ("-", P_ADD),
                 "*": ("*", P_MUL), "/": ("/", P_MUL), "%": ("%", P_MUL)}
        gop, prec = table[op]
        # C# '/' between two ints is integer division; GDScript does the same (warning silenced at file top).
        # comparison against null needs no change.
        left = self.wrap_prec(l, prec)
        right = self.wrap_prec(r, prec + 1 if op not in ("&&", "||") else prec)
        return f"{left} {gop} {right}", prec

    def receiver(self, obj: Node) -> Node:
        """An unresolved capitalised identifier used as a receiver is a class name (Input, InputMap) and keeps its spelling."""
        if obj.k == "id" and obj["name"][:1].isupper() and obj["name"] not in self.fields \
                and obj["name"] not in self.methods and self.scope.get(obj["name"]) == "?":
            return N("raw", text=obj["name"])
        return obj

    def member(self, e: Node) -> str:
        obj, name = e["obj"], e["name"]
        key = None
        if obj.k == "id":
            key = f"{obj['name']}.{name}"
        elif obj.k == "member" and obj["obj"].k == "id":
            key = f"{obj['obj']['name']}.{obj['name']}.{name}"
        if key in STATIC_MEMBERS:
            return STATIC_MEMBERS[key]
        if obj.k == "member" and obj["obj"].k in ("id", "raw") and obj["name"] in DOTTED_ENUMS:
            owner = obj["obj"]["name"] if obj["obj"].k == "id" else obj["obj"]["text"]
            return f"{owner}.{DOTTED_ENUMS[obj['name']]}{upper_snake(name)}"
        if obj.k == "id" and obj["name"] in DOTTED_ENUMS and obj["name"] not in self.fields:
            return f"{DOTTED_OWNER.get(obj['name'], 'Control')}.{DOTTED_ENUMS[obj['name']]}{upper_snake(name)}"
        if obj.k == "id" and obj["name"] in ENUM_PREFIX:
            return ENUM_PREFIX[obj["name"]] + upper_snake(name)
        if obj.k == "id" and obj["name"] == "InputPromptService" and name == "Instance":
            return 'get_node_or_null("/root/InputPromptService")'
        if obj.k == "id" and obj["name"][:1].isupper() and name in CONST_NAMES and obj["name"] not in self.fields:
            return f"{obj['name']}.{upper_snake(name)}"
        if obj.k == "id" and obj["name"] == "Colors":
            return "Color." + upper_snake(name)
        if obj.k == "id" and obj["name"] == "Mathf":
            return {"Pi": "PI", "Tau": "TAU"}.get(name, name)
        if obj.k == "member" and obj["name"] == "SignalName":
            return snake(name)
        if obj.k == "id" and obj["name"] == "SignalName":
            return snake(name)
        # properties that became methods
        if name in self.prop_methods:
            return f"{self.wrap_prec(obj, P_ATOM)}.{snake(name)}()"
        if name in self.fields and obj.k == "lit" and obj["text"] == "this":
            return f"self.{self.fields[name][0]}"
        o = self.wrap_prec(self.receiver(obj), P_ATOM)
        if name == "Length" and obj.k != "id":
            return f"{o}.size()"
        if name in ("Length",) or name == "Count":
            return f"{o}.size()"
        if obj.k == "id" and obj["name"][:1].isupper() and obj["name"] not in self.fields and name[:1].isupper() \
                and obj["name"] not in self.scope.vars:
            # static enum-like access (Type.Member): constants are UPPER_SNAKE
            return f"{o}.{upper_snake(name) if self.looks_like_constant(obj['name'], name) else snake(name)}"
        return f"{o}.{self.member_name(name, obj.k == 'lit' and obj['text'] == 'this')}"

    def looks_like_constant(self, cls: str, name: str) -> bool:
        return cls in ("Colors", "Vector2", "Vector3") or (name.isupper() and len(name) > 1)

    def member_name(self, name: str, own: bool = False) -> str:
        """GDScript spelling of a member; this class's own fields/methods only apply to `this.x`."""
        if own and name in self.fields:
            return self.fields[name][0]
        if own and name in self.methods:
            return self.methods[name][0]
        return snake(name)

    def interp(self, e: Node, as_template: bool = False):
        """Interpolated string: a "%s" format by default, or (template, args) when [as_template]."""
        fmt = ""
        args = []
        for part in e["parts"]:
            if isinstance(part, str):
                fmt += part.replace("%", "%%") if not as_template else part.replace("{", "{{").replace("}", "}}")
            else:
                expr, spec = part
                text = self.expr(expr)
                if as_template:
                    fmt += "{%d%s}" % (len(args), (":" + spec) if spec else "")
                    args.append(text)
                else:
                    ph, text = self.printf_piece(expr, spec, text)
                    fmt += ph
                    args.append(text)
        if as_template:
            return gd_string(fmt), "[" + ", ".join(args) + "]" if args else "[]"
        if not args:
            return gd_string(fmt)
        body = args[0] if len(args) == 1 else ", ".join(args)
        return f"{gd_string(fmt)} % [{body}]"

    def printf_piece(self, expr: Node, spec: str, text: str) -> tuple[str, str]:
        """printf placeholder for one interpolation hole (handles :F1 and :D2)."""
        m = re.fullmatch(r"([FfDdNn])(\d*)", spec or "")
        if m:
            kind, digits = m.group(1).upper(), m.group(2)
            if kind == "F":
                return f"%.{digits or 2}f", text
            if kind == "D":
                return (f"%0{digits}d" if digits else "%d"), text
        t = self.infer(expr)
        return ("%d" if t == "int" else "%s"), text

    def init_lines(self, target: str, e: Node) -> list[str]:
        """Property assignments for `new T { A = 1 }`, written against [target]."""
        out = []
        outer, self.pending = self.pending, []  # hoisted lines of the surrounding statement must survive
        for name, val in e["init"] or []:
            if name is None:
                out.append(f"# TODO(cs2gd): collection initializer item on {target}")
                self.todo += 1
                continue
            text = self.expr(val)
            out.extend(self.pending)
            self.pending = []
            out.append(f"{target}.{snake(name)} = {text}")
        self.pending = outer
        return out

    def new(self, e: Node, ty_hint: str | None) -> str:
        ty = e["type"] or ty_hint
        if e["init"] and (ty or "").rstrip("?") not in ("Vector2", "Vector3", "Rect2", "Color") and not (ty or "").startswith(("List", "Dictionary", "Godot.Collections")) \
                and all(n is not None for n, _ in e["init"]):
            self.node_n += 1
            tmp = f"_n{self.node_n}"
            plain = N("new", type=e["type"], args=e["args"], init=None)
            self.pending.append(f"var {tmp} = {self.new(plain, ty_hint)}")
            self.pending.extend(self.init_lines(tmp, e))
            return tmp
        ty = (ty or "").rstrip("?")
        args = ", ".join(self.expr(a) for _, a in e["args"])
        if ty in ("Vector2", "Vector3", "Vector2I", "Rect2", "Rect2I", "Color", "Transform2D", "Quaternion", "Basis"):
            gd = {"Vector2I": "Vector2i", "Rect2I": "Rect2i"}.get(ty, ty)
            return f"{gd}({args})"
        m = re.match(r"(?:List|System\.Collections\.Generic\.List)<(.+)>$", ty)
        if m:
            if e["init"]:
                return "[" + ", ".join(self.expr(v) for _, v in e["init"]) + "]"
            return "[]"
        if ty.startswith(("Dictionary", "Godot.Collections.Dictionary")):
            if e["init"]:
                return "{" + ", ".join(f"{self.expr(k)}: {self.expr(v)}" for k, v in e["init"]) + "}"
            return "{}"
        if ty == "":
            self.todo += 1
            return "null  # TODO(cs2gd): target-typed new() without a known type"
        if ty.startswith(("Godot.Collections.Array", "Array")) and "<" not in ty:
            return "[]"
        if ty in ("AtlasTexture", "Label", "ColorRect", "Control", "Panel", "Button", "Node", "Node2D", "Tween",
                  "RichTextLabel", "TextureRect", "VBoxContainer", "HBoxContainer", "MarginContainer", "CanvasLayer",
                  "AudioStreamPlayer", "Timer", "StyleBoxFlat", "SpriteFrames", "Line2D", "Polygon2D", "CpuParticles2D",
                  "AnimatedSprite2D", "Sprite2D", "AcceptDialog", "GridContainer", "ScrollContainer", "PanelContainer",
                  "ShaderMaterial", "Image", "RandomNumberGenerator", "StringBuilder", "TextureProgressBar", "ProgressBar"):
            base = f"{ty}.new({args})"
            if e["init"]:
                self.pending.append(f"# TODO(cs2gd): object initializer on {ty}: " + ", ".join(n or "?" for n, _ in e["init"]))
                self.todo += 1
            return base
        if e["init"]:
            self.todo += 1
            return f"{ty}.new({args})  # TODO(cs2gd): object initializer"
        return f"{ty}.new({args})"

    def call(self, e: Node, ty_hint: str | None) -> str:
        fn = e["fn"]
        if fn.k == "member" and fn["obj"].k == "id" and fn["obj"]["name"] not in ("Mathf", "Math", "MathF", "WildfireText", "GD", "Callable", "string", "String", "GodotObject"):
            fn = Node("member", dict(fn.a, obj=self.receiver(fn["obj"])))
        args = e["args"]
        if fn.k == "member" and fn.get("safe") and fn["name"] != "ObserveInput":
            obj = self.expr(fn["obj"])
            plain_fn = Node("member", dict(fn.a, safe=False))
            inner = self.call(Node("call", {"fn": plain_fn, "args": args}), ty_hint)
            return f"({inner} if {obj} != null else null)"
        if fn.k == "member" and fn["name"] == "ObserveInput":
            return f"MenuSettingsManager._call({self.expr(fn['obj'])}, \"observe_input\", [{', '.join(self.expr(a) for _, a in args)}])  # TODO(final switch): call the GDScript autoload directly"
        if fn.k == "member" and fn["obj"].k == "id" and fn["obj"]["name"] == "Callable" and fn["name"] == "From" and args:
            return self.callable_of(args[0][1])
        # Math helpers
        if fn.k == "member" and fn["obj"].k == "id" and fn["obj"]["name"] in ("Mathf", "Math", "MathF"):
            return self.math_call(fn["name"], args)
        if fn.k == "id" and fn["name"] in ("Lerp",) and "Lerp" not in self.methods:
            return f"lerpf({', '.join(self.expr(a) for _, a in args)})"
        if fn.k == "member" and fn["obj"].k == "id" and fn["obj"]["name"] in ("string", "String") and args:
            first = self.wrap_prec(args[0][1], P_ATOM)
            if fn["name"] == "IsNullOrEmpty":
                return f"{first}.is_empty()"
            if fn["name"] == "IsNullOrWhiteSpace":
                return f"{first}.strip_edges().is_empty()"
            if fn["name"] == "Join" and len(args) == 2:
                return f"{first}.join({self.expr(args[1][1])})"
        if fn.k == "member" and fn["obj"].k == "id" and fn["obj"]["name"] == "GodotObject" and fn["name"] == "IsInstanceValid":
            return f"is_instance_valid({self.expr(args[0][1])})"
        if fn.k == "member" and fn["name"] in ("StartsWith", "EndsWith", "Contains", "Equals") and len(args) == 2 \
                and args[1][1].k == "member" and args[1][1]["obj"].k == "id" and args[1][1]["obj"]["name"] == "StringComparison":
            ci = "IgnoreCase" in args[1][1]["name"]
            recv = self.wrap_prec(fn["obj"], P_ATOM) if fn["name"] != "Equals" else ""
            a0 = self.wrap_prec(args[0][1], P_ATOM)
            gd = {"StartsWith": "begins_with", "EndsWith": "ends_with", "Contains": "contains"}.get(fn["name"], "")
            if fn["name"] == "Equals":
                return f"{self.wrap_prec(fn['obj'], P_ATOM)}.to_lower() == {a0}.to_lower()" if ci else f"{self.wrap_prec(fn['obj'], P_ATOM)} == {a0}"
            return f"{recv}.to_lower().{gd}({a0}.to_lower())" if ci else f"{recv}.{gd}({self.expr(args[0][1])})"
        if fn.k == "member" and fn["name"] == "TrueForAll" and len(args) == 2:
            return f"{self.wrap_prec(args[0][1], P_ATOM)}.all({self.expr(args[1][1])})"
        if fn.k == "member" and fn["obj"].k == "id" and fn["obj"]["name"] == "WildfireText":
            return self.wildfire_call(fn["name"], args)
        if (fn.k == "member" and fn["name"] == "EmitSignal" or fn.k == "id" and fn["name"] == "EmitSignal") and args:
            sig = args[0][1]
            name = sig["name"] if sig.k == "member" else sig.get("name", "signal")
            rest = ", ".join(self.expr(a) for _, a in args[1:])
            return f"{snake(name)}.emit({rest})"
        if fn.k == "member" and fn["name"] in ("GetNode", "GetNodeOrNull") and fn.get("targs"):
            path = self.expr(args[0][1])
            ty = gd_type(fn["targs"][0])
            call = f"{self.wrap_prec(fn['obj'], P_ATOM)}.{snake(fn['name'])}({path})"
            return f"{call} as {ty}" if fn["name"] == "GetNodeOrNull" or True else call
        if fn.k == "member" and fn["name"] == "GetNode" and not fn.get("targs"):
            return f"{self.wrap_prec(fn['obj'], P_ATOM)}.get_node({self.expr(args[0][1])})"
        if fn.k == "member" and fn["name"] == "Load" and fn["obj"].k == "id" and fn["obj"]["name"] == "GD":
            cast = f" as {gd_type(fn['targs'][0])}" if fn.get("targs") else ""
            return f"load({self.expr(args[0][1])}){cast}"
        if fn.k == "member" and fn["obj"].k == "id" and fn["obj"]["name"] == "GD" and fn["name"] in ("Print", "PrintErr", "PushWarning", "PushError"):
            gd = {"Print": "print", "PrintErr": "push_error", "PushWarning": "push_warning", "PushError": "push_error"}[fn["name"]]
            return f"{gd}({self.expr(args[0][1])})"
        # Named arguments of Godot draw calls
        if fn.k == "id" and fn["name"] in NAMED_PARAMS or fn.k == "member" and fn["name"] in NAMED_PARAMS:
            name = fn["name"]
            args = self.order_named(name, args)
        arg_text = []
        for n, a in args:
            arg_text.append(self.expr(a))
        a = ", ".join(arg_text)
        if fn.k == "id":
            return f"{self.name_of(fn['name'])}({a})"
        if fn.k == "member":
            nm = fn["name"]
            obj = fn["obj"]
            if nm in STR_METHODS and (self.infer(obj) == "String" or nm in ("TrimEnd", "TrimStart", "StartsWith", "EndsWith")):
                return f"{self.wrap_prec(obj, P_ATOM)}.{STR_METHODS[nm]}({a})"
            if nm == "Trim" and not args:
                return f"{self.wrap_prec(obj, P_ATOM)}.strip_edges()"
            if nm == "AsGodotObject" and not args:
                return self.expr(obj)
            if nm in VARIANT_CONVERSIONS and not args:
                return f"{VARIANT_CONVERSIONS[nm]}({self.expr(obj)})"
            if nm == "ToString" and not args:
                return f"str({self.expr(obj)})"
            if nm == "Contains" and obj.k != "id" or nm in ("Contains",) and self.infer(obj) == "String":
                return f"{self.wrap_prec(obj, P_ATOM)}.contains({a})"
            if nm == "Add" and True:
                return f"{self.wrap_prec(obj, P_ATOM)}.append({a})"
            if nm == "Rotated":
                return f"{self.wrap_prec(obj, P_ATOM)}.rotated({a})"
            if nm in ("Lerp",):
                return f"{self.wrap_prec(obj, P_ATOM)}.lerp({a})"
            if nm in self.prop_methods:
                return f"{self.wrap_prec(obj, P_ATOM)}.{snake(nm)}({a})"
            if nm == "GetStringSize":
                return f"{self.wrap_prec(obj, P_ATOM)}.get_string_size({a})"
            if nm == "CallDeferred":
                return f"{self.wrap_prec(obj, P_ATOM)}.call_deferred({a})"
            if nm == "Instance" or nm == "Exists":
                pass
            if obj.k == "id" and obj["name"] == "ResourceLoader" and nm == "Exists":
                return f"ResourceLoader.exists({a})"
            return f"{self.wrap_prec(obj, P_ATOM)}.{self.member_name(nm, obj.k == 'lit' and obj['text'] == 'this')}({a})"
        return f"({self.expr(fn)}).call({a})"

    def order_named(self, name: str, args: list) -> list:
        """Reorders `name: value` arguments to GDScript's positional order, filling defaults."""
        if not any(n for n, _ in args):
            return args
        params = NAMED_PARAMS[name]
        pos = [a for n, a in args if n is None]
        named = {n: a for n, a in args if n}
        out = []
        for i, p in enumerate(params):
            if i < len(pos):
                out.append((None, pos[i]))
            elif p in named:
                out.append((None, named[p]))
            elif any(q in named for q in params[i + 1:]):
                default = DEFAULTS.get(name, {}).get(p, "null")
                out.append((None, N("raw", text=default)))
            else:
                break
        return out

    def math_call(self, name: str, args: list) -> str:
        types = [self.infer(a) for _, a in args]
        texts = [self.expr(a) for _, a in args]
        ints = bool(types) and all(t == "int" for t in types)
        a = ", ".join(texts)
        if name in MATH_FIXED:
            return f"{MATH_FIXED[name]}({a})"
        simple = {"Min": ("mini" if ints else "minf"), "Max": ("maxi" if ints else "maxf"),
                  "Abs": ("absi" if ints else "absf"), "Clamp": ("clampi" if ints else "clampf"),
                  "PosMod": ("posmod" if ints else "fposmod"), "Sign": ("signi" if ints else "signf"),
                  "Lerp": "lerpf", "FloorToInt": "floori", "CeilToInt": "ceili", "RoundToInt": "roundi"}
        if name == "Min" or name == "Max":
            if len(args) > 2:
                fn = "mini" if ints else "minf"
                if name == "Max":
                    fn = "maxi" if ints else "maxf"
                nested = texts[0]
                for t in texts[1:]:
                    nested = f"{fn}({nested}, {t})"
                return nested
        if name == "Lerp":
            return f"lerpf({a})"
        if name in simple:
            return f"{simple[name]}({a})"
        return f"{snake(name)}({a})  # TODO(cs2gd): Mathf.{name}"

    def wildfire_call(self, name: str, args: list) -> str:
        """WildfireText helpers: keep key + template + args, converting interpolated strings."""
        m = {"Get": "get_text", "Interpolate": "interpolate", "SetText": "set_text", "DisplayValue": "display_value",
             "KeyValue": "key_value", "TemplateValue": "template_value", "EnglishUppercase": "english_uppercase",
             "Bind": "bind", "FormatNamed": "format_named"}.get(name, snake(name))
        # the template argument is the last string-like argument of Interpolate / SetText / TemplateValue
        idx = {"Interpolate": 1, "SetText": 3, "TemplateValue": 1, "Bind": 3}.get(name)
        out = []
        for i, (n, a) in enumerate(args):
            if idx is not None and i == idx and a.k == "istr":
                tmpl, arr = self.interp(a, as_template=True)
                out.append(tmpl)
                if arr != "[]":
                    out.append(arr)
            elif name == "DisplayValue" and n == "englishUppercase":
                out.append(self.expr(a))
            else:
                out.append(self.expr(a))
        return f"WildfireText.{m}({', '.join(out)})"


def strip_xml(text: str) -> str:
    """Removes XML doc tags and entities from a /// comment line."""
    text = re.sub(r"</?[a-zA-Z][^>]*>", " ", text)
    text = text.replace("&lt;", "<").replace("&gt;", ">").replace("&amp;", "&")
    return re.sub(r"\s+", " ", text).strip()


def wrap(text: str, width: int) -> list[str]:
    """Greedy word wrap."""
    lines, cur = [], ""
    for word in text.split():
        if cur and len(cur) + 1 + len(word) > width:
            lines.append(cur)
            cur = word
        else:
            cur = f"{cur} {word}".strip()
    if cur:
        lines.append(cur)
    return lines


def gd_string(text: str) -> str:
    """A GDScript string literal for [text]."""
    out = text.replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n").replace("\t", "\\t").replace("\r", "\\r")
    return f'"{out}"'


# `raw` nodes carry already-translated text (used for default arguments).
_old_ex = Emitter.ex


def _ex_with_raw(self, e, ty_hint=None):
    if e.k == "raw":
        return e["text"], P_ATOM
    return _old_ex(self, e, ty_hint)


Emitter.ex = _ex_with_raw


def scan_class_names() -> set:
    """Names of project classes (class_name in .gd files) plus Godot singletons used as static receivers."""
    names = {"ThemeDB", "Input", "OS", "GD", "Mathf", "Math", "Colors", "Vector2", "Vector3", "ResourceLoader",
             "TranslationServer", "AudioServer", "DisplayServer", "Engine", "ProjectSettings", "Tween", "Time",
             "FileAccess", "DirAccess", "Image", "Color", "Rect2", "TextServer", "Control", "Node", "Key", "JoyButton",
             "WildfireText", "Environment", "RenderingServer", "Json", "Variant", "Callable", "Array", "Dictionary"}
    for path in (ROOT / "scripts").rglob("*.gd"):
        m = re.search(r"^class_name\s+(\w+)", path.read_text(encoding="utf-8"), re.M)
        if m:
            names.add(m.group(1))
    for path in (ROOT / "scripts").rglob("*.cs"):
        names.add(path.stem)
    return names


KNOWN_CLASSES: set = set()


def scan_const_names() -> set:
    """Names declared `const` in scripts/ui; static access to them is UPPER_SNAKE in GDScript."""
    names = set()
    for path in (ROOT / "scripts").rglob("*.cs"):
        for m in re.finditer(r"\bconst\s+[\w<>\[\]?]+\s+(\w+)\s*=", path.read_text(encoding="utf-8-sig")):
            names.add(m.group(1))
    return names


def scan_prop_methods() -> set:
    """Names of expression-bodied properties across scripts/ui, which become methods when translated."""
    names = set()
    for path in (ROOT / "scripts" / "ui").glob("*.cs"):
        text = path.read_text(encoding="utf-8-sig")
        for m in re.finditer(r"public\s+(?:static\s+)?[\w<>\[\]?,. ]+?\s+(\w+)\s*=>", text):
            names.add(m.group(1))
    return names


def convert(path: Path, prop_methods: set | None = None) -> tuple[str, int]:
    """Translates one C# file; returns (GDScript text, number of TODO markers)."""
    if not KNOWN_CLASSES:
        KNOWN_CLASSES.update(scan_class_names())
        CONST_NAMES.update(scan_const_names())
    src = path.read_text(encoding="utf-8-sig")
    cls = Parser(lex(src)).parse_class()
    em = Emitter(cls, prop_methods if prop_methods is not None else scan_prop_methods(), path.name)
    text = em.emit()
    return text, text.count("TODO(cs2gd)")


def target_path(path: Path) -> Path:
    """scripts/ui/TokyoStage.cs -> scripts/ui/tokyo_stage.gd"""
    return path.with_name(snake(path.stem) + ".gd")


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("files", nargs="+")
    ap.add_argument("--stdout", action="store_true", help="print instead of writing the .gd file")
    args = ap.parse_args()
    props = scan_prop_methods()
    KNOWN_CLASSES.update(scan_class_names())
    CONST_NAMES.update(scan_const_names())
    status = 0
    for name in args.files:
        path = Path(name)
        try:
            text, todos = convert(path, props)
        except SyntaxError as err:
            print(f"{path}: cannot translate: {err}", file=sys.stderr)
            status = 1
            continue
        if args.stdout:
            sys.stdout.write(text)
        else:
            target_path(path).write_text(text, encoding="utf-8", newline="\n")
            print(f"{path} -> {target_path(path)} ({todos} TODO)")
    return status


if __name__ == "__main__":
    sys.exit(main())
