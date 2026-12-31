"""Only fixed, disposable fixtures are accepted by this packaged self-test."""
import tempfile
import time
from pathlib import Path
from threading import Event


def verify(root, goal):
    from app_gui import App
    from agent_core import Agent
    from llm_router import Settings
    from tools import Drive, Browser, screenshot
    if goal != "create file task.txt with Verified NAIKA 42":
        raise ValueError("Fixed test task required")

    def check(value, name):
        if not value:
            raise RuntimeError(name)
        print("E2E " + name, flush=True)

    with tempfile.TemporaryDirectory() as tmp:
        drive = Drive(Path(tmp)/"drive")
        ui = App(root, drive)
        ui.cfg = Settings()
        root.update()
        root.event_generate("<Motion>", x=250, y=150, warp=True)
        root.update()
        check(ui.go.winfo_exists(), "workspace GUI")
        ui.task.insert("1.0", goal)
        ui.go.invoke()
        deadline = time.monotonic()+20
        while ui.running and time.monotonic()<deadline:
            root.update()
            if ui.dialog:
                ui.dialog(True)
            time.sleep(.03)
        check(not ui.running and "Verified task.txt" in ui.chat.get("1.0","end")
              and (drive.root/"task.txt").read_text()=="Verified NAIKA 42", "file write and readback")
        ui.task.insert("1.0","create file refused.txt with blocked")
        ui.go.invoke()
        while ui.running and time.monotonic()<deadline:
            root.update()
            if ui.dialog:
                ui.dialog(False)
            time.sleep(.03)
        check(not ui.running and not (drive.root/"refused.txt").exists(), "approval rejection")
        ui.task.insert("1.0","create file stopped.txt with cancelled")
        ui.go.invoke()
        ui.panic()
        while ui.running and time.monotonic()<deadline:
            root.update()
            time.sleep(.03)
        check(not ui.running and ui.stop.is_set() and not (drive.root/"stopped.txt").exists(),"panic stop")
        check(screenshot().startswith(b"\x89PNG"), "screen capture")
        root.destroy()

        browser = Browser(Event())
        try:
            browser.start()
            browser.page.set_content('<input id="item"><button onclick="document.title=document.querySelector(\'input\').value">Apply</button>')
            browser.page.fill("#item", "NAIKA browser 42")
            browser.page.click("button")
            check(browser.page.title()=="NAIKA browser 42", "browser form")
        finally:
            browser.close()
        # No model call. Navigate, extract, save and independently read a public page.
        def allow(name, text, image):
            return name in ("browse","extract","write_text","read_text")
        agent = Agent(Settings(private=False), drive, allow, Event(), lambda s:None, lambda b:None)
        answer = agent.run("save page https://example.org/ as web.txt")
        check("Verified web.txt" in answer and "Example Domain" in (drive.root/"web.txt").read_text(), "web to file")
