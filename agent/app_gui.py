"""Tk stays on the main thread. The worker owns the model and browser."""
import io
import sys
import base64
import os
import json
import queue
import threading
import time
import tkinter as tk
from tkinter import ttk, filedialog, messagebox, scrolledtext
from pathlib import Path

from agent_core import Agent
from voice import Voice, telugu, unpack
from llm_router import Settings, HOME, PROVIDERS, save_keys, split_keys, loopback, Router
from tools import Drive, DESKTOP

BG, CARD, INK, ACCENT = "#101822", "#1b2939", "#edf4ff", "#75e1ca"


def photo(data, size):
    from PIL import Image, ImageTk
    image = Image.open(io.BytesIO(data))
    image.thumbnail(size)
    return ImageTk.PhotoImage(image)


def area(parent, height=6):
    return scrolledtext.ScrolledText(parent, height=height, wrap="word",
        bg=CARD, fg=INK, insertbackground=INK, relief="flat", padx=10, pady=8)


class App:
    def __init__(self, root, drive=None, bridge=False):
        self.bridge = bridge
        self.root = root
        root.title("NAIKA  •  Agent workspace")
        root.geometry("1050x750")
        root.minsize(820, 600)
        root.configure(bg=BG)
        style = ttk.Style()
        style.theme_use("clam")
        style.configure(".", font=("Segoe UI", 10), background=BG, foreground=INK)
        style.configure("TButton", padding=8, background=CARD)
        style.map("TButton", background=[("active", "#38516d")])
        style.configure("TEntry", fieldbackground=CARD, foreground=INK)
        style.configure("Title.TLabel", font=("Segoe UI", 17, "bold"), foreground=ACCENT)
        style.map("TCheckbutton", background=[("active", BG)])
        self.cfg = Settings()
        self.config_path = HOME / "settings.json"
        try:
            d = json.loads(self.config_path.read_text("utf8"))
            self.cfg.url = loopback(d["url"])
            self.cfg.local_model = d["local_model"]
            self.cfg.models.update({p: str(d["models"][p]) for p in PROVIDERS})
        except (OSError, KeyError, ValueError, TypeError):
            pass
        self.drive = drive or Drive()
        self.events = queue.Queue()
        self.voice = Voice(self.events)
        self.pending = None
        self.goal = ""
        self.agent = None
        self.cooldown, self.offset = {}, {}
        self.stop = threading.Event()
        self.running = False
        self.dialog = None
        self.closing = False
        self.mode = tk.StringVar(value="PRIVATE · Local Ollama")
        self.safe = tk.BooleanVar(value=True)
        self.vision = tk.BooleanVar(value=False)
        bar = ttk.Frame(root)
        bar.pack(fill="x", padx=16, pady=12)
        ttk.Label(bar, text="NAIKA   /   Agent", style="Title.TLabel").pack(side="left")
        ttk.Label(bar, textvariable=self.mode).pack(side="left", padx=18)
        self.settings_btn = ttk.Button(bar, text="Settings", command=self.settings)
        self.settings_btn.pack(side="right")
        self.mount = ttk.Button(bar, text="Add read-only folder", command=self.add_folder)
        self.mount.pack(side="right", padx=8)
        body = ttk.Frame(root)
        body.pack(fill="both", expand=True, padx=16)
        body.columnconfigure((0, 1), weight=1, uniform="half")
        body.rowconfigure(1, weight=2)
        body.rowconfigure(3, weight=1)
        for col, title in enumerate(("Task chat", "Latest screen or browser frame")):
            ttk.Label(body, text=title).grid(row=0, column=col, sticky="w", pady=6)
        self.chat = area(body)
        self.chat.grid(row=1, column=0, sticky="nsew", padx=(0, 5))
        self.preview = tk.Label(body, bg=CARD, fg=INK, text="No image captured")
        self.preview.grid(row=1, column=1, sticky="nsew")
        ttk.Label(body, text="Execution log").grid(row=2, column=0, sticky="w", pady=6)
        self.logs = area(body, 5)
        self.logs.grid(row=3, column=0, columnspan=2, sticky="nsew")
        self.chat.config(state="disabled")
        self.logs.config(state="disabled")
        self.task = area(root, 3)
        self.task.pack(fill="x", padx=16, pady=8)
        controls = ttk.Frame(root)
        controls.pack(fill="x", padx=16, pady=(0, 14))
        self.options = [ttk.Checkbutton(controls, text="Safe Approval Mode", variable=self.safe),
                        ttk.Checkbutton(controls, text="Screen + vision", variable=self.vision)]
        for w in self.options:
            w.pack(side="left", padx=5)
        tk.Button(controls, text="STOP  ·  Esc", bg="#ae3244", fg="white",
                  command=self.panic, padx=15, pady=7).pack(side="right")
        if self.bridge:
            self.mic = ttk.Button(controls,text="Mic on",command=lambda:print("toggle",flush=True))
            self.mic.pack(side="left",padx=6)
        self.go = ttk.Button(controls, text="Run task", command=self.run)
        self.go.pack(side="right", padx=10)
        root.bind_all("<Escape>", lambda e: self.panic())
        root.protocol("WM_DELETE_WINDOW", self.close)
        root.after(60, self.poll)
        self.append(self.logs, "Drive " + str(self.drive.root) + "\nStop by moving the pointer to the top-left corner.")
        self.append(self.logs, "Try list files, create file ideas.txt with Hello, or enter a goal for your model.")
        self.task.focus_set()

    @staticmethod
    def append(widget, text):
        widget.config(state="normal")
        widget.insert("end", text + "\n")
        widget.see("end")
        widget.config(state="disabled")

    def settings(self):
        if self.running:
            return
        w = tk.Toplevel(self.root, bg=BG)
        w.title("Inference settings")
        w.transient(self.root)
        w.grab_set()
        private = tk.BooleanVar(value=self.cfg.private)
        ttk.Checkbutton(w, text="Private · local inference only, no browser tools",
                        variable=private).grid(row=0, column=0, columnspan=3, pady=12)
        entries = {}

        def field(row, col, name, value="", secret=False):
            box = ttk.Entry(w, width=33, show="*" if secret else "")
            box.insert(0, value)
            box.grid(row=row, column=col, padx=6, pady=6)
            entries[name] = box
        ttk.Label(w, text="Ollama").grid(row=1, column=0)
        field(1, 1, "url", self.cfg.url)
        field(1, 2, "model", self.cfg.local_model)
        ttk.Label(w, text="Cloud model ID").grid(row=2, column=1)
        ttk.Label(w, text="Keys, comma-separated").grid(row=2, column=2)
        for i, p in enumerate(PROVIDERS, 3):
            ttk.Label(w, text=p).grid(row=i, column=0, padx=8)
            field(i, 1, p, self.cfg.models[p])
            field(i, 2, p+"keys", secret=True)
        persist = tk.BooleanVar()
        ttk.Checkbutton(w, text="Save new keys to the operating system credential store",
                        variable=persist).grid(row=7, column=0, columnspan=3, pady=8)
        ttk.Label(w, text="Blank keys keep existing credentials. Enter - to clear. Blank model disables a provider.\n"
                  "Cloud requests may incur charges. Only configure accounts you control.").grid(
                      row=8, column=0, columnspan=3, padx=14, pady=6)

        def save():
            try:
                url = loopback(entries["url"].get().strip())
                local = entries["model"].get().strip()
                models = {p: entries[p].get().strip() for p in PROVIDERS}
                if not private.get() and not any(models.values()):
                    raise ValueError("Enter a cloud model ID")
                keys = self.cfg.keys.copy()
                for p in PROVIDERS:
                    raw = entries[p+"keys"].get().strip()
                    if raw:
                        if raw == "-":
                            save_keys(p, "")
                            keys[p] = ()
                        else:
                            if persist.get():
                                save_keys(p, raw)
                            keys[p] = split_keys(raw)
                HOME.mkdir(parents=True, exist_ok=True, mode=0o777 if os.name == "nt" else 0o700)
                config = {"url": url, "local_model": local, "models": models}
                temp = self.config_path.with_suffix(".tmp")
                temp.write_text(json.dumps(config), encoding="utf8")
                temp.replace(self.config_path)
                self.cfg = Settings(private.get(), url, local, models, keys)
                self.mode.set("PRIVATE · Local Ollama" if private.get() else "CLOUD · Approval required")
                w.destroy()
            except Exception:
                messagebox.showerror("Settings", "Check the local URL, model ID and credential store.", parent=w)
        ttk.Button(w, text="Save settings", command=save).grid(row=9, column=1, pady=12)

    def add_folder(self):
        path = filedialog.askdirectory()
        if not path:
            return
        try:
            alias = self.drive.grant_read(path, lambda t, d, im: messagebox.askyesno(t, d, default="no"))
            self.append(self.logs, alias + " → " + path)
        except PermissionError:
            self.append(self.logs, "Folder not added")

    def panic(self):
        self.pending = None
        self.voice.cancel()
        if self.bridge:
            print("mute",flush=True)
        self.stop.set()
        if self.dialog:
            self.dialog()
        if self.running:
            self.append(self.logs, "Stop requested. No further steps permitted.")

    def close(self):
        self.closing = True
        self.panic()
        if not self.running:
            self.root.destroy()

    def approve(self, title, text, image):
        answer = queue.Queue()
        self.events.put(("ask", (title, text, image, answer)))
        while not self.stop.is_set():
            try:
                ok = answer.get(timeout=.1)
                if ok and title in DESKTOP:
                    self.events.put(("log", "Focus your target window within 3 seconds"))
                    return not self.stop.wait(3)
                return ok and not self.stop.is_set()
            except queue.Empty:
                continue
        return False

    def ask(self, title, text, image, answer):
        if self.stop.is_set():
            answer.put(False)
            return
        w = tk.Toplevel(self.root, bg=BG)
        w.title("Approve · " + title)
        w.transient(self.root)
        w.grab_set()
        ttk.Label(w, text=title, style="Title.TLabel").pack(pady=6)
        if title in DESKTOP:
            ttk.Label(w, text="After approval focus the intended app within 3 seconds.").pack()
        if image:
            w.img = photo(image, (610, 235))
            ttk.Label(w, image=w.img).pack()
        box = area(w, 11)
        box.insert("end", text)
        box.config(state="disabled")
        box.pack(padx=10, pady=8, fill="both", expand=True)

        def resolve(ok=False):
            if self.dialog:
                self.dialog = None
                w.destroy()
                answer.put(ok)
        self.dialog = resolve
        w.protocol("WM_DELETE_WINDOW", resolve)
        ttk.Button(w, text="Reject", command=resolve).pack(side="left", padx=10, pady=8)
        ttk.Button(w, text="Approve once", command=lambda: resolve(True)).pack(side="right", padx=10)

    def spoken(self, text):
        import re
        text = text.strip()[:1800]
        if not text or self.closing:
            return
        self.append(self.chat,"మీరు · "+text)
        if self.bridge:
            print("heard "+base64.b64encode(text.encode()).decode(),flush=True)
        if text.casefold().strip(" .!?।") in {"stop","cancel","ఆపు","ఆగు","ఆపండి","ఆపేయ్","స్టాప్","రద్దు చేయి"}:
            self.panic()
            return
        if not self.running:
            if self.task.get("1.0","end").strip():
                self.append(self.logs,"ఇప్పటికే టైప్ చేసిన పనిని ముందు పూర్తి చేయండి.")
                return
            self.task.insert("1.0",text)
            self.run()
            return
        # Cancel the old plan. Keep verified history and duplicate-write guards.
        self.pending = (self.pending or self.goal)+"\nLatest user correction: "+text
        # Resolve a filename correction before any pending file creation is approved.
        create = re.fullmatch(r"(?:create|write) (?:a )?file (\S+) (?:with|containing) (.+)",self.goal,re.I|re.S)
        change = re.fullmatch(r"(?:filename|file name|ఫైల్ పేరు|పేరు|name)(?: to| ని)?\s+([\w.-]+)(?: గా|గా)?(?: మార్చు| మార్చండి| change cheyyi)?[.!]?",text,re.I)
        if create and change and self.dialog and self.agent and not self.agent.tried:
            self.pending = "create file "+change.group(1).rstrip(".")+" with "+create.group(2)
        self.stop.set()
        if self.dialog:
            self.dialog()
        self.append(self.logs,"మార్పు అందింది. మిగిలిన పనిని మళ్లీ ప్లాన్ చేస్తున్నాను.")

    def run(self, revised=None):
        goal = revised or self.task.get("1.0", "end").strip()
        if self.running or not goal:
            return
        self.cfg.safe, self.cfg.vision = self.safe.get(), self.vision.get()
        if not revised and self.cfg.vision and not messagebox.askyesno("Screen access",
                "Capture the entire primary display during this task? Hide sensitive windows first.",
                default="no"):
            return
        self.goal = goal
        previous = self.agent if revised else None
        self.running = True
        if self.bridge:
            print('working', flush=True)
        self.stop = threading.Event()
        if not revised:
            self.task.delete("1.0", "end")
        self.append(self.chat, "You · " + goal)
        self.preview.config(image="", text="Waiting for a frame")
        self.preview.img = None
        for w in [self.go, self.settings_btn, self.mount, *self.options]:
            w.config(state="disabled")

        def worker():
            try:
                def log(s):
                    self.events.put(("log", s))
                router = Router(self.cfg, self.approve, self.stop, log)
                router.cooldown, router.offset = self.cooldown, self.offset
                agent = Agent(self.cfg, self.drive, self.approve, self.stop, log,
                              lambda b: self.events.put(("image", b)), router)
                if previous:
                    agent.history = previous.history
                    agent.tried = previous.tried
                self.agent = agent
                agent.telugu = True
                result = telugu(agent.run(goal))
                if not self.stop.is_set():
                    self.events.put(("reply", result))
            except InterruptedError:
                self.events.put(("log", "Stopped"))
            except Exception as e:
                detail = str(e)[:400] if type(e) in (RuntimeError, ValueError, PermissionError) else type(e).__name__
                self.events.put(("log", "Task ended · " + detail))
                if not self.stop.is_set():
                    self.events.put(("reply","పని పూర్తి కాలేదు. మోడల్ సెట్టింగ్స్, అనుమతులు చూడండి. "+detail))
            finally:
                self.events.put(("done", None))
        threading.Thread(target=worker, daemon=True).start()

    def poll(self):
        if self.running and not self.stop.is_set():
            x, y = self.root.winfo_pointerxy()
            if 0 <= x <= 2 and 0 <= y <= 2:
                self.panic()
        while not self.events.empty():
            name, value = self.events.get_nowait()
            if name == "voice":
                revision, text = value
                if revision == self.voice.generation and self.voice.active:
                    self.spoken(text)
            elif name == "mic":
                self.mic.config(text="Mic off • వింటున్నాను" if value else "Mic on")
            elif name == "disconnect":
                self.close()
                if not self.running:
                    return
            elif name == "done":
                self.running = False
                if self.closing:
                    self.root.destroy()
                    return
                for w in [self.go, self.settings_btn, self.mount, *self.options]:
                    w.config(state="normal")
                if self.pending:
                    updated, self.pending = self.pending, None
                    self.run(updated)
            elif name == "ask":
                self.ask(*value)
            elif name == "log":
                self.append(self.logs, time.strftime("%H:%M:%S  ") + value)
            elif name == "image" and not self.stop.is_set():
                self.preview.img = photo(value, (max(300, self.preview.winfo_width()-10),
                                                  max(150, self.preview.winfo_height()-10)))
                self.preview.config(image=self.preview.img, text="")
            elif name == "reply" and not self.stop.is_set():
                if self.bridge:
                    self.voice.say(value)
                    print("reply " + base64.b64encode(value.encode()).decode(), flush=True)
                self.append(self.chat, "Agent · " + value + "\n")
        self.root.after(60, self.poll)


def main():
    root = tk.Tk()
    if "--check-workspace" in sys.argv:
        from workspace_check import verify
        verify(root, base64.b64decode(sys.stdin.buffer.readline()).decode())
        return
    bridge = "--naika" in sys.argv
    drive = Drive(Path(os.environ["LOCALAPPDATA"]) / "NAIKA" / "My_AI_Drive") if bridge else None
    app = App(root, drive, bridge)
    if bridge:
        raw = sys.stdin.buffer.readline()
        if not raw:
            return
        goal = base64.b64decode(raw).decode()
        def disconnect():
            while True:
                line = sys.stdin.buffer.readline(1000000)
                if not line:
                    break
                if line.startswith(b"mic "):
                    app.voice.active = line.strip()==b"mic on"
                    if not app.voice.active:
                        app.voice.cancel()
                    app.events.put(("mic",app.voice.active))
                elif line.startswith(b"sound "):
                    app.voice.sound = line.strip()==b"sound on"
                elif line.startswith(b"pcm "):
                    app.voice.feed(unpack(line))
            app.voice.active=False
            app.voice.cancel()
            app.stop.set()
            app.events.put(("disconnect", None))
        threading.Thread(target=disconnect, daemon=True).start()
        print("ready", flush=True)
        if goal and not app.stop.is_set():
            app.task.insert("1.0", goal)
            root.after(200, lambda: None if app.stop.is_set() or app.closing else app.run())
    root.mainloop()
    if bridge:
        os._exit(0)


if __name__ == "__main__":
    main()
