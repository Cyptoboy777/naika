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

    import base64, sys, re
    from voice import Recognizer, unpack, synthesize
    recognizer = Recognizer()
    errors = total = 0
    def words(value):
        return re.findall(r"[\u0c00-\u0c7fA-Za-z0-9]+",value.lower())
    for k in range(4):
        clip = unpack(sys.stdin.buffer.readline())
        ref = base64.b64decode(sys.stdin.buffer.readline()).decode()
        actual = recognizer.decode(clip)
        native = words(re.sub(r"\([^)]*\)", "", ref))
        heard = words(actual)
        row = list(range(len(heard)+1))
        for i,x in enumerate(native,1):
            new = [i]
            for j,y in enumerate(heard,1):
                new.append(min(row[j]+1,new[-1]+1,row[j-1]+(x!=y)))
            row = new
        total += len(native)
        errors += row[-1]
        print("E2E human",k,"edits",row[-1],"/",len(native),"transcript",actual.encode("unicode_escape").decode()[:160],flush=True)
        check(bool(heard),"human decoded "+str(k))
    print("E2E WER",errors,total,flush=True)
    check(errors<total, "real Telugu mixed speech")
    check(len(synthesize("మార్పు అందింది. పని పూర్తయింది."))>10000,"Telugu speech synthesis")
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
        check(not ui.running and "తనిఖీ చేశాను. task.txt" in ui.chat.get("1.0","end")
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
        ui.task.insert("1.0","create file old.txt with Revised")
        ui.go.invoke()
        deadline=time.monotonic()+12
        while ui.dialog is None and time.monotonic()<deadline:
            root.update()
            time.sleep(.03)
        check(ui.dialog is not None, "pending approval")
        ui.voice.active=True
        ui.events.put(("voice",(ui.voice.generation,"ఫైల్ పేరు revised.txt గా మార్చు")))
        # Dispatch the correction before approving anything else.
        while ui.pending is None and ui.goal.startswith("create file old") and time.monotonic()<deadline:
            root.update()
            time.sleep(.03)
        while (ui.running or ui.pending) and time.monotonic()<deadline:
            root.update()
            if ui.dialog and "revised.txt" in ui.goal:
                ui.dialog(True)
            time.sleep(.03)
        check(not (drive.root/"old.txt").exists() and (drive.root/"revised.txt").read_text()=="Revised",
              "midtask correction")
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
        pages = [("https://raw.githubusercontent.com/Cyptoboy777/naika/fc65271c73b00d2d334a1764ed3eef2b2aa48a68/README.md", "NAIKA"),
                 ("https://www.python.org/","Python"), ("https://example.com/", "Example Domain")]
        for i,(url,expected) in enumerate(pages):
            name = f"web{i}.txt"
            agent = Agent(Settings(private=False), drive, allow, Event(),
                          lambda s: print("E2E step", s, flush=True), lambda b:None)
            try:
                answer = agent.run(f"save page {url} as {name}")
                content = (drive.root/name).read_text(encoding="utf8")
                if expected in content and answer.startswith("Verified"):
                    print("E2E URL", url, len(content), flush=True)
                    check(True, "web to file")
                    break
            except Exception as exc:
                print("E2E exception", type(exc).__name__,str(exc).splitlines()[0][:220], flush=True)
        else:
            raise RuntimeError("No public page was saved and verified")
