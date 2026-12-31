"""Bounded tools. All operations are serialized by the agent worker."""
import ipaddress
import io
import json
import os
from pathlib import Path
import re
import shutil
import socket
import subprocess
import tempfile
import time
from urllib.parse import urlsplit, quote_plus
import uuid
from llm_router import BASE, RESOURCES

LIMIT = 65536
SCHEMAS = {
    "list_files": {"path": str}, "search_files": {"name": str},
    "read_text": {"path": str}, "write_text": {"path": str, "text": str},
    "mkdir": {"path": str}, "move_file": {"path": str, "destination": str},
    "delete_file": {"path": str}, "browse": {"url": str},
    "web_search": {"query": str}, "extract": {"selector": str},
    "fill": {"selector": str, "text": str}, "browser_click": {"selector": str},
    "run_code": {"language": str, "code": str},
    "screen": {}, "click": {"x": int, "y": int}, "move": {"x": int, "y": int},
    "type_text": {"text": str}, "press": {"key": str},
}
WEB = {"browse", "web_search", "extract", "fill", "browser_click"}
DESKTOP = {"click", "move", "type_text", "press"}
MUTATE = DESKTOP | {"write_text", "delete_file", "move_file", "mkdir", "run_code",
                    "fill", "browser_click", "browse", "web_search"}


def definitions(private, vision):
    for name, params in SCHEMAS.items():
        if (private and name in WEB) or (not vision and name in DESKTOP | {"screen"}):
            continue
        props = {k: {"type": "integer" if v is int else "string"} for k, v in params.items()}
        yield {"type": "function", "function": {"name": name,
               "description": name.replace("_", " "),
               "parameters": {"type": "object", "properties": props,
                              "required": list(props), "additionalProperties": False}}}


def validate(name, args):
    if name not in SCHEMAS or type(args) is not dict or set(args) != set(SCHEMAS[name]):
        raise ValueError("Invalid tool or argument names")
    for key, kind in SCHEMAS[name].items():
        if type(args[key]) is not kind or (kind is str and (
                len(args[key].encode()) > LIMIT or "\0" in args[key])):
            raise ValueError("Invalid argument " + key)


def linked(p):
    return p.is_symlink() or getattr(p, "is_junction", lambda: False)() or (
        p.exists() and bool(getattr(p.lstat(), "st_file_attributes", 0) & 0x400))


class Drive:
    def __init__(self, root=None):
        self.root = Path(root or BASE / "My_AI_Drive").absolute()
        if linked(self.root):
            raise PermissionError("Drive cannot be a link")
        self.root.mkdir(mode=0o777 if os.name == "nt" else 0o700, parents=True, exist_ok=True)
        self.root = self.root.resolve(strict=True)
        self.mounts = {}

    def grant_read(self, folder, approve):
        folder = Path(folder).resolve(strict=True)
        if not folder.is_dir() or folder == Path(folder.anchor):
            raise PermissionError("Choose a specific folder")
        if not approve("Allow read access for this session?", str(folder), None):
            raise PermissionError("Folder declined")
        alias = "@folder" + str(len(self.mounts) + 1)
        self.mounts[alias] = folder
        return alias

    def path(self, raw, write=False):
        if not raw or "\\" in raw or ":" in raw or raw.startswith("/") or "\0" in raw:
            raise PermissionError("Use relative paths with /")
        parts = raw.split("/")
        root = self.root
        if parts[0].startswith("@"):
            if write or parts[0] not in self.mounts:
                raise PermissionError("Outside writable drive")
            root = self.mounts[parts.pop(0)]
        if linked(root) or not root.is_dir():
            raise PermissionError("Drive changed")
        p = root
        if parts == ["."] and not write:
            return p
        for part in parts:
            if (part in ("", ".", "..") or part.endswith((" ", ".")) or
                    re.match(r"(?i)^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)", part)):
                raise PermissionError("Unsafe path")
            p = p / part
            if linked(p):
                raise PermissionError("Links forbidden")
        if not p.resolve().is_relative_to(root) or (p.is_file() and p.stat().st_nlink > 1):
            raise PermissionError("Outside drive or hard linked")
        return p

    def execute(self, name, a, stop):
        if name == "search_files":
            found = []
            for i, (parent, dirs, files) in enumerate(os.walk(self.root, followlinks=False)):
                if stop.is_set():
                    raise InterruptedError()
                if i >= 1000:
                    break
                dirs[:] = [d for d in dirs if not linked(Path(parent)/d)]
                for f in files:
                    p = Path(parent)/f
                    if a["name"].casefold() in f.casefold() and not linked(p):
                        found.append(p.relative_to(self.root).as_posix())
                        if len(found) >= 100:
                            return found
            return found
        p = self.path(a["path"], name in MUTATE)
        if name == "list_files":
            import itertools
            return sorted(x.name + ("/" if x.is_dir() else "")
                          for x in itertools.islice(p.iterdir(), 200) if not linked(x))
        if name == "mkdir":
            p.mkdir(mode=0o777 if os.name == "nt" else 0o700)
            return {"created": p.is_dir()}
        if name == "read_text":
            if not p.is_file():
                raise ValueError("Regular file required")
            with p.open("rb") as src:
                data = src.read(LIMIT + 1)
            if len(data) > LIMIT:
                raise ValueError("File exceeds 64 KiB")
            return data.decode("utf-8-sig")
        if name == "write_text":
            if p.exists() and not p.is_file():
                raise PermissionError("Regular file required")
            data = a["text"].encode()
            with tempfile.NamedTemporaryFile(dir=p.parent, delete=False) as f:
                tmp = Path(f.name)
                f.write(data)
            try:
                if stop.is_set():
                    raise InterruptedError()
                os.replace(tmp, p)
                return {"bytes": len(data), "verified": p.read_bytes() == data}
            finally:
                tmp.unlink(missing_ok=True)
        if not p.is_file():
            raise ValueError("Regular file required")
        if name == "move_file":
            target = self.path(a["destination"], True)
            if target.exists():
                raise FileExistsError("Destination exists")
            p.rename(target)
            return {"moved": target.is_file() and not p.exists()}
        if name == "delete_file":
            p.unlink()
            return {"deleted": not p.exists()}
        raise ValueError("Unknown drive operation")


def check_code(language, code):
    if language not in {"python", "sh"} or not code.strip() or len(code) > 12000:
        raise ValueError("Use python or sh with up to 12000 characters")
    forbidden = (r"(?i)\b(rm|rmdir|del|erase|format|mkfs|diskpart|reg|regedit|winreg|"
                 r"shutdown|reboot|sudo|mount|umount|dd|powershell|cmd|chmod|chown|"
                 r"unlink|rmtree|remove|subprocess|eval|exec|system|popen)\b|/dev/|/proc/")
    if re.search(forbidden, code):
        raise PermissionError("Blocked script operation")


def run_sandbox(language, code, stop):
    check_code(language, code)
    exe = shutil.which("docker")
    if not exe:
        raise RuntimeError("Local Docker required. Host execution disabled.")
    endpoint = "npipe:////./pipe/docker_engine" if os.name == "nt" else "unix:///var/run/docker.sock"
    cli = [exe, "--host", endpoint]
    name = "personal-ai-" + uuid.uuid4().hex
    cmd = cli + ["run", "--name", name, "--rm", "--pull=never", "--network=none",
                 "--read-only", "--cap-drop=ALL", "--security-opt=no-new-privileges",
                 "--user=65534:65534", "--pids-limit=32", "--memory=192m", "--cpus=0.5",
                 "--ulimit", "nofile=64:64", "--tmpfs", "/tmp:rw,noexec,nosuid,size=16m",
                 "--workdir=/tmp", "--log-driver=none", "-i", "python:3.12-alpine"]
    cmd += ["python", "-I", "-B", "-"] if language == "python" else ["/bin/sh", "-s"]
    if stop.is_set():
        raise InterruptedError()
    flags = getattr(subprocess, "CREATE_NO_WINDOW", 0)
    with tempfile.TemporaryFile() as output:
        proc = subprocess.Popen(cmd, stdin=subprocess.PIPE, stdout=output,
                                stderr=subprocess.STDOUT, creationflags=flags)
        try:
            deadline = time.monotonic() + 15
            data = code.encode()
            while True:
                if stop.is_set():
                    raise InterruptedError()
                if time.monotonic() > deadline or os.fstat(output.fileno()).st_size > LIMIT:
                    raise TimeoutError("Sandbox time or output limit")
                try:
                    proc.communicate(data, timeout=.1)
                    break
                except subprocess.TimeoutExpired:
                    data = None
            output.seek(0)
            return {"exit": proc.returncode, "output": output.read(LIMIT).decode(errors="replace")}
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait(timeout=3)
                subprocess.run(cli + ["rm", "-f", name], timeout=6, capture_output=True,
                               creationflags=flags)


def public_url(url):
    u = urlsplit(url)
    if u.scheme != "https" or not u.hostname or u.username is not None or u.port not in (443, None):
        raise PermissionError("Public HTTPS on port 443 required")
    for addr in socket.getaddrinfo(u.hostname, 443):
        ip = ipaddress.ip_address(addr[4][0])
        if not ip.is_global or ip.is_multicast:
            raise PermissionError("Private destinations blocked")
    return url


class Browser:
    def __init__(self, stop):
        self.stop, self.driver, self.page = stop, None, None

    def start(self):
        if self.page:
            return
        bundled = RESOURCES / "playwright" / "driver" / "package" / ".local-browsers"
        if bundled.is_dir():
            os.environ["PLAYWRIGHT_BROWSERS_PATH"] = str(bundled)
        from playwright.sync_api import sync_playwright
        self.driver = sync_playwright().start()
        self.browser = self.driver.chromium.launch(headless=True, chromium_sandbox=True)
        ctx = self.browser.new_context(accept_downloads=False, service_workers="block")
        ctx.set_default_timeout(12000)
        ctx.route("**/*", self.route)
        ctx.route_web_socket("**/*", lambda ws: ws.close())
        self.page = ctx.new_page()
        ctx.on("page", lambda page: page.close() if page != self.page else None)

    def route(self, route):
        try:
            if self.stop.is_set():
                return route.abort()
            public_url(route.request.url)
        except (OSError, ValueError):
            return route.abort()
        route.continue_()

    def execute(self, name, a):
        self.start()
        page = self.page
        if name in {"browse", "web_search"}:
            url = a["url"] if name == "browse" else "https://www.google.com/search?q=" + quote_plus(a["query"])
            response = page.goto(public_url(url), wait_until="domcontentloaded", timeout=25000)
            if response is None or not response.ok:
                raise RuntimeError("Page unavailable, HTTP " + str(response.status if response else "unknown"))
        else:
            public_url(page.url)
            el = page.locator(a["selector"])
            if name == "extract":
                return el.inner_text()[:12000]
            if name == "fill":
                if el.evaluate("e => e.type==='password' || (e.autocomplete||'').startsWith('cc-') || e.autocomplete==='one-time-code'"):
                    raise PermissionError("Sensitive field")
                el.fill(a["text"])
                return {"verified": el.input_value() == a["text"]}
            el.click()
        return {"url": page.url[:1000], "title": page.title()[:300],
                "text": page.locator("body").inner_text()[:6000]}

    def close(self):
        if self.driver:
            self.driver.stop()


def screenshot():
    import mss
    from PIL import Image
    with mss.mss() as grabber:
        shot = grabber.grab(grabber.monitors[1])
        image = Image.frombytes("RGB", shot.size, shot.rgb)
    image.thumbnail((1280, 900))
    buf = io.BytesIO()
    image.save(buf, format="PNG")
    return buf.getvalue()


def desktop(name, a, stop):
    import pyautogui as gui
    gui.FAILSAFE = True
    gui.PAUSE = .08
    if stop.is_set():
        raise InterruptedError()
    try:
        if name in ("click", "move"):
            x, y = a["x"], a["y"]
            if not gui.onScreen(x, y) or min(x, y) < 1:
                raise ValueError("Outside primary display")
            (gui.click if name == "click" else gui.moveTo)(x, y)
        elif name == "type_text":
            if len(a["text"]) > 500 or not re.fullmatch("[ -~]+", a["text"]):
                raise ValueError("Desktop typing supports printable ASCII only")
            for c in a["text"]:
                if stop.is_set():
                    raise InterruptedError()
                gui.write(c)
        elif name == "press":
            if a["key"] not in ("tab", "enter", "esc", "left", "right", "up", "down", "space"):
                raise PermissionError("Key blocked")
            gui.press(a["key"])
        return {"pointer": list(gui.position()), "input_sent": True}
    except gui.FailSafeException:
        stop.set()
        raise InterruptedError("Corner stop") from None


class Tools:
    def __init__(self, cfg, drive, approve, stop):
        self.cfg, self.drive, self.approve, self.stop = cfg, drive, approve, stop
        self.browser = Browser(stop)

    def call(self, name, args):
        validate(name, args)
        if self.stop.is_set():
            raise InterruptedError()
        if self.cfg.private and name in WEB:
            raise PermissionError("Web disabled in private mode")
        if name in DESKTOP | {"screen"} and not self.cfg.vision:
            raise PermissionError("Enable desktop vision first")
        if name == "run_code":
            check_code(**args)
        if self.cfg.safe or name in MUTATE:
            details = json.dumps(args, ensure_ascii=False, indent=2)
            if name in WEB and self.browser.page:
                details = self.browser.page.url + "\n" + details
            if not self.approve(name, details, screenshot() if name in DESKTOP else None):
                raise PermissionError("Action declined")
        if self.stop.is_set():
            raise InterruptedError()
        if name in WEB:
            return self.browser.execute(name, args)
        if name == "run_code":
            return run_sandbox(stop=self.stop, **args)
        if name == "screen":
            return {"preview": "Primary monitor captured"}
        if name in DESKTOP:
            return desktop(name, args, self.stop)
        return self.drive.execute(name, args, self.stop)
