import json
import os
from pathlib import Path
import uuid
import shutil
import threading
import unittest
from unittest.mock import Mock, patch
from agent_core import Agent, plan_from
from llm_router import Settings, Router, loopback, split_keys, retry_seconds
from tools import Drive, Tools, check_code, public_url, validate, run_sandbox, definitions

OK = (200, None, b'{"choices":[{"message":{"content":"ok"}}]}')
MSG = [{"role": "user", "content": "hello"}]


class Tests(unittest.TestCase):
    def setUp(self):
        self.tmp = Path.cwd() / ("test_" + uuid.uuid4().hex)
        self.tmp.mkdir()
        self.addCleanup(shutil.rmtree, self.tmp)
        self.drive = Drive(self.tmp/"drive")
        self.stop = threading.Event()
        self.yes = Mock(return_value=True)
        self.cfg = Settings(safe=False)
        self.tools = Tools(self.cfg, self.drive, self.yes, self.stop)

    def cloud(self, *responses):
        self.cfg.private = False
        self.cfg.models = {"GEMINI": "g", "GROQ": "groq"}
        self.cfg.keys = {"GEMINI": ("first", "second"), "GROQ": ("third",)}
        self.net = Mock(side_effect=responses)
        return Router(self.cfg, self.yes, self.stop, Mock(), self.net)

    def test_loopback(self):
        self.assertEqual(loopback("http://localhost:11434/v1"), "http://127.0.0.1:11434/v1")
        for url in ("http://localhost.example/v1", "http://localhost@evil.io/v1",
                    "http://127.0.0.1/v1?x", "http://10.0.0.1/v1", "file:///v1"):
            with self.assertRaises(ValueError):
                loopback(url)

    def test_private_no_fallback_or_redirect(self):
        router = self.cloud((302, None, b""))
        self.cfg.private = True
        with self.assertRaises(RuntimeError):
            router.chat(MSG)
        self.net.assert_called_once()
        self.assertEqual(self.net.call_args.args[:2], ("http://127.0.0.1:11434/v1", ""))
        self.yes.assert_not_called()

    def test_image_tool_payload(self):
        router = self.cloud(OK)
        self.assertEqual(router.chat(MSG, b"\x89PNG\r\n\x1a\n123", [{"type": "function"}])["content"], "ok")
        data = json.loads(self.net.call_args.args[2])
        self.assertIn("base64", data["messages"][0]["content"][1]["image_url"]["url"])
        self.assertEqual(data["tool_choice"], "auto")
        self.assertEqual(MSG[0]["content"], "hello")

    def test_cooldown(self):
        r = self.cloud((429, "120", b""), OK, OK)
        r.chat(MSG)
        r.chat(MSG)
        self.assertEqual([c.args[1] for c in self.net.call_args_list], ["first","second","second"])
        self.assertEqual(retry_seconds("bad"), 60)

    def test_fallback_requires_new_approval(self):
        r = self.cloud((503, None, b""), OK)
        r.chat(MSG)
        self.assertEqual(self.yes.call_count, 2)
        self.assertEqual(self.net.call_args.args[1], "third")

    def test_decline_no_request(self):
        r = self.cloud(OK)
        self.yes.return_value = False
        with self.assertRaises(PermissionError):
            r.chat(MSG)
        self.net.assert_not_called()

    def test_stop_during_request(self):
        r = self.cloud(OK)
        self.net.side_effect = lambda *args: (self.stop.set(), OK)[1]
        with self.assertRaises(InterruptedError):
            r.chat(MSG)

    def test_key_input(self):
        self.assertEqual(split_keys(" a,, b , a "), ("a","b"))
        self.assertNotIn("secret", repr(Settings(keys={"GROQ": ("secret",)})))

    def test_paths(self):
        for p in ("../file", "/root", "C:/Users", "file:stream", "CON.txt",
                  "x\\..\\file", "a/../z", "@folder9/x", ".", "x."):
            with self.assertRaises(PermissionError):
                self.drive.path(p, True)

    def test_hard_link(self):
        src = self.tmp / "outside"
        src.write_text("secret")
        os.link(src, self.drive.root / "alias")
        with self.assertRaises(PermissionError):
            self.drive.path("alias")

    def test_mount(self):
        folder = self.tmp/"docs"
        folder.mkdir()
        (folder/"file").write_text("data")
        alias = self.drive.grant_read(folder, self.yes)
        args = {"path": alias+"/file"}
        self.assertEqual(self.tools.call("read_text", args), "data")
        with self.assertRaises(PermissionError):
            self.tools.call("delete_file", args)

    def test_file_lifecycle(self):
        call = self.tools.call
        call("mkdir", {"path": "notes"})
        self.assertTrue(call("write_text", {"path":"one", "text":"తెలుగు"})["verified"])
        call("move_file", {"path":"one", "destination":"notes/test"})
        self.assertEqual(call("search_files", {"name":"test"}), ["notes/test"])
        self.assertEqual(call("read_text", {"path":"notes/test"}), "తెలుగు")
        call("delete_file", {"path":"notes/test"})
        self.assertEqual(call("list_files", {"path":"notes"}), [])
        self.assertEqual(self.yes.call_count, 4)

    def test_reject_mandatory(self):
        self.cfg.vision = True
        self.yes.return_value = False
        with patch("tools.screenshot", return_value=b"image"):
            for tool, args in [("delete_file", {"path":"a"}), ("click", {"x":10,"y":10}),
                               ("run_code", {"language":"python", "code":"print(2)"})]:
                with self.assertRaises(PermissionError):
                    self.tools.call(tool, args)

    def test_sanitizer(self):
        for command in ("rm -rf /", "FORMAT c:", "del /s x", "reg add HKCU", "import winreg"):
            with self.assertRaises(PermissionError):
                check_code("sh", command)
        with patch("tools.shutil.which", return_value=None):
            with self.assertRaises(RuntimeError):
                run_sandbox("python", "print(2)", self.stop)

    def test_web_policy(self):
        with self.assertRaises(PermissionError):
            self.tools.call("browse", {"url":"https://example.org"})
        for url in ("http://example.org", "file:///secrets", "https://127.0.0.1/"):
            with self.assertRaises(PermissionError):
                public_url(url)
        self.assertFalse(any(t["function"]["name"]=="browse" for t in definitions(True,False)))

    def test_schema(self):
        with self.assertRaises(ValueError):
            validate("click", {"x":True,"y":5})
        with self.assertRaises(ValueError):
            plan_from({"tool_calls":[{},{}]})

    def test_replan(self):
        model = Mock()
        def read(p):
            return {"tool_calls":[{"function":{"name":"read_text","arguments":{"path":p}}}]}
        (self.drive.root/"real").write_text("ok")
        model.chat.side_effect = [read("missing"), read("real"),
            {"content":json.dumps({"status":"done","reason":"read","answer":"ok"})}]
        agent = Agent(self.cfg,self.drive,self.yes,self.stop,Mock(),Mock(),model)
        self.assertEqual(agent.run("read real"), "ok")
        self.assertEqual(model.chat.call_count, 3)

    def test_stopped_no_write(self):
        self.stop.set()
        with self.assertRaises(InterruptedError):
            self.tools.call("write_text", {"path":"x","text":"no"})
        self.assertFalse((self.drive.root/"x").exists())


if __name__ == "__main__":
    unittest.main()
