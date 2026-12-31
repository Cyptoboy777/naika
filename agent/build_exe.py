"""Build only on the target OS and CPU architecture."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parent


def run(*args):
    subprocess.run([sys.executable, *args], cwd=ROOT, check=True)


if __name__ == "__main__":
    if sys.version_info < (3, 12):
        raise SystemExit("Python 3.12+ required")
    os.environ["PLAYWRIGHT_BROWSERS_PATH"] = "0"
    run("-m", "unittest", "-v", "test_agent")
    run("-m", "playwright", "install", "--only-shell", "chromium")
    run("-m", "PyInstaller", "--noconfirm", "--clean", "--onefile", "--console" if "--naika" in sys.argv else "--windowed",
        "--name", "PersonalAIAgent", "--collect-all", "playwright",
        "--collect-submodules", "keyring.backends", "--collect-all", "mss",
        "--copy-metadata", "keyring", "app_gui.py")
    binary = ROOT / "dist" / ("PersonalAIAgent.exe" if os.name == "nt" else "PersonalAIAgent")
    with binary.open("rb") as f:
        checksum = hashlib.file_digest(f, "sha256").hexdigest()
    (binary.parent / "SHA256.txt").write_text(f"{checksum}  {binary.name}\n", encoding="ascii")
    print(binary, checksum)
