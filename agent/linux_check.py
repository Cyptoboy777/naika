"""Run real, no-key CPU inference and an isolated script against disposable data."""
from pathlib import Path
from threading import Event
import tempfile
from agent_core import Agent
from llm_router import Settings
from tools import Drive


def check():
    with tempfile.TemporaryDirectory() as tmp:
        drive = Drive(Path(tmp)/"drive")
        def allow(name, details, image):
            return name in ("read_text", "run_code")
        def task():
            return Agent(Settings(local_model="qwen2.5:1.5b"), drive, allow, Event(), print, lambda _: None)
        p = drive.root / "shipping.txt"
        p.write_text("The warehouse shipped 4827 cartons of tea to Hyderabad today.")
        answer = task().run("summarize file shipping.txt")
        if "4827" not in answer.replace(",", ""):
            raise RuntimeError("Summary did not preserve the quantity")
        print("E2E local Ollama file summary:", answer)
        # A second task goes through the unrestricted planner and assessor, not the shortcut.
        seen = []
        def read_only(name, details, image):
            if name != "read_text":
                return False
            seen.append(name)
            return True
        worker = Agent(Settings(local_model="qwen2.5:1.5b"), drive, read_only, Event(), print, lambda _:None)
        result = worker.run("Call the read_text tool once using exactly the relative path 'shipping.txt' without a leading slash or folder. "
                            "Return the number of cartons from the file as digits only. "
                            "Once the result is visible, the task is done.")
        if not seen or "4827" not in result.replace(",", ""):
            raise RuntimeError("Live planner did not retrieve the file value")
        print("E2E Ollama planner to executor to assessor verified")
        for language,code in [("python","print(6*7)"), ("sh","echo $((6*7))")]:
            result = task().tools.call("run_code", {"language":language,"code":code})
            if result["exit"] or result["output"].strip()!="42":
                raise RuntimeError(result["output"])
            print("E2E container",language,"verified")


if __name__ == "__main__":
    check()
