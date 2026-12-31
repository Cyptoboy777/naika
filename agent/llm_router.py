"""OpenAI-compatible inference. No ambient proxies, redirects or automatic tool execution."""
import base64
import hashlib
import http.client
import json
import os
import re
import threading
import time
from dataclasses import dataclass, field
from datetime import timezone
from email.utils import parsedate_to_datetime
from pathlib import Path
from urllib.parse import urlsplit
import sys

PROVIDERS = {
    "GEMINI": "https://generativelanguage.googleapis.com/v1beta/openai",
    "NVIDIA": "https://integrate.api.nvidia.com/v1",
    "GROQ": "https://api.groq.com/openai/v1",
    "OPENROUTER": "https://openrouter.ai/api/v1",
}
SERVICE = "PersonalAIAgent.v1"
HOME = Path.home() / ".personal_ai_agent"
BASE = Path(sys.executable if getattr(sys, "frozen", False) else __file__).resolve().parent
RESOURCES = Path(getattr(sys, "_MEIPASS", BASE))


def split_keys(raw):
    return tuple(dict.fromkeys(k.strip() for k in raw.split(",") if k.strip()))


def vault():
    import keyring
    backend = keyring.get_keyring()
    if type(backend).__module__ not in {
        "keyring.backends.Windows", "keyring.backends.macOS", "keyring.backends.SecretService"
    }:
        raise RuntimeError("No supported OS credential store. Use session keys instead.")
    return backend


def save_keys(provider, raw):
    if provider not in PROVIDERS:
        raise ValueError("Unknown provider")
    backend = vault()
    if raw.strip():
        backend.set_password(SERVICE, provider, ",".join(split_keys(raw)))
    elif backend.get_password(SERVICE, provider):
        backend.delete_password(SERVICE, provider)


def get_keys(provider):
    raw = os.getenv(provider + "_API_KEYS", "")
    if not raw:
        try:
            raw = vault().get_password(SERVICE, provider) or ""
        except Exception:
            return ()
    return split_keys(raw)


@dataclass
class Settings:
    private: bool = True
    url: str = "http://localhost:11434/v1"
    local_model: str = "qwen2.5:7b"
    models: dict = field(default_factory=lambda: {
        p: os.getenv(p + "_MODEL", "") for p in PROVIDERS
    })
    keys: dict = field(default_factory=dict, repr=False)
    safe: bool = True
    vision: bool = False


def loopback(url):
    u = urlsplit(url)
    if (u.scheme != "http" or u.hostname not in ("localhost", "127.0.0.1", "::1")
            or u.username is not None or u.password is not None or u.query or u.fragment
            or u.path.rstrip("/") != "/v1" or u.port == 0):
        raise ValueError("Use a loopback HTTP /v1 endpoint")
    host = "[::1]" if u.hostname == "::1" else "127.0.0.1"
    return f"http://{host}:{u.port or 11434}/v1"


def retry_seconds(value):
    try:
        return max(1, int(value))
    except (ValueError, TypeError):
        try:
            date = parsedate_to_datetime(value)
            if date.tzinfo is None:
                date = date.replace(tzinfo=timezone.utc)
            return max(1, int(date.timestamp() - time.time()) + 1)
        except Exception:
            return 60


def post(endpoint, key, body):
    u = urlsplit(endpoint)
    cls = http.client.HTTPSConnection if u.scheme == "https" else http.client.HTTPConnection
    conn = cls(u.hostname, u.port, timeout=90)
    try:
        headers = {"Content-Type": "application/json"}
        if key:
            if not re.fullmatch(r"[\x21-\x7e]+", key):
                raise ValueError("Invalid key format")
            headers["Authorization"] = "Bearer " + key
        conn.request("POST", u.path + "/chat/completions", body, headers)
        response = conn.getresponse()
        data = response.read(2_000_001)
        if len(data) > 2_000_000:
            raise ValueError("Oversized model response")
        return response.status, response.getheader("Retry-After"), data
    finally:
        conn.close()


class Router:
    def __init__(self, settings, approve, stop, log=print, transport=post):
        self.cfg, self.approve, self.stop = settings, approve, stop
        self.log, self.transport = log, transport
        self.cooldown, self.offset = {}, {}
        self.lock = threading.Lock()

    def routes(self):
        if self.cfg.private:
            name = self.cfg.local_model.strip()
            if not name or "cloud" in name.lower() or "/" in name or "://" in name:
                raise ValueError("Select a local Ollama model tag")
            yield "OLLAMA", loopback(self.cfg.url), name, ("",)
            return
        for p, endpoint in PROVIDERS.items():
            model = self.cfg.models.get(p, "").strip()
            if not model:
                continue
            keys = self.cfg.keys[p] if p in self.cfg.keys else get_keys(p)
            if keys:
                yield p, endpoint, model, tuple(dict.fromkeys(keys))

    def chat(self, messages, image=None, tools=None):
        with self.lock:
            return self._chat(messages, image, tools)

    def _chat(self, messages, image, tools):
        messages = list(messages)
        if image:
            if len(image) > 5_000_000 or not image.startswith(b"\x89PNG\r\n\x1a\n"):
                raise ValueError("Expected PNG up to 5 MB")
            if messages[-1]["role"] != "user":
                raise ValueError("Attach screenshots to a user turn")
            url = "data:image/png;base64," + base64.b64encode(image).decode()
            messages[-1] = {"role": "user", "content": [
                {"type": "text", "text": messages[-1]["content"]},
                {"type": "image_url", "image_url": {"url": url}}]}
        failures = []
        for provider, endpoint, model, keys in self.routes():
            payload = dict(model=model, messages=messages, stream=False)
            if provider == 'OLLAMA':
                payload['temperature'] = 0
            if tools:
                payload.update(tools=tools, tool_choice="auto")
            body = json.dumps(payload, ensure_ascii=False).encode()
            if len(body) > 8_000_000:
                raise ValueError("Request too large")
            start = self.offset.get(provider, 0)
            approved = False
            for n in range(len(keys)):
                if self.stop.is_set():
                    raise InterruptedError()
                i = (start + n) % len(keys)
                key = keys[i]
                token = (provider, hashlib.sha256(key.encode()).digest())
                if self.cooldown.get(token, 0) > time.monotonic():
                    failures.append(provider + " cooling down")
                    continue
                if provider != "OLLAMA" and not approved:
                    details = json.dumps(payload, ensure_ascii=False, indent=2)
                    if image:
                        details = details.replace(url, "[attached screen image]")
                    if not self.approve("Send to " + provider + " · " + model,
                                        "Includes retries on configured keys. Charges may apply.\n" + details, image):
                        raise PermissionError("Cloud request declined")
                    approved = True
                if self.stop.is_set():
                    raise InterruptedError()
                self.offset[provider] = (i + 1) % len(keys)
                try:
                    status, retry, data = self.transport(endpoint, key, body)
                except (OSError, http.client.HTTPException):
                    failures.append(provider + " unavailable")
                    break
                if self.stop.is_set():
                    raise InterruptedError()
                if status == 429:
                    seconds = retry_seconds(retry)
                    self.cooldown[token] = time.monotonic() + seconds
                    self.log(f"{provider} key {i+1} cooling down for {seconds}s")
                    failures.append(provider + " rate limited")
                    continue
                if status in (401, 403):
                    failures.append(provider + " rejected credentials")
                    continue
                if status != 200:
                    failures.append(f"{provider} HTTP {status}")
                    break
                try:
                    answer = json.loads(data)["choices"][0]["message"]
                    if not isinstance(answer, dict) or not (answer.get("content") or answer.get("tool_calls")):
                        raise ValueError()
                    self.log(provider + " · " + model)
                    return answer
                except (KeyError, IndexError, TypeError, ValueError):
                    failures.append(provider + " returned invalid data")
                    break
        raise RuntimeError(", ".join(dict.fromkeys(failures)) or "Configure a provider model and key")
