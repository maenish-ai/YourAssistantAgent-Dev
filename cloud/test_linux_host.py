import hashlib
import http.client
import importlib.util
import json
import os
from pathlib import Path
import socket
import ssl
import subprocess
import sys
import tempfile
import time
import unittest
import uuid

import linux_host


@unittest.skipUnless(sys.platform == "linux", "Linux service")
class Host(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.key = self.root / "owner.key"

    def test_private_key(self):
        key = linux_host.owner_key(self.root)
        self.assertEqual(key, linux_host.owner_key(self.root))
        self.key.chmod(0o644)
        with self.assertRaises(SystemExit):
            linux_host.owner_key(self.root)
        self.key.rename(self.root/"original")
        self.key.symlink_to(self.root/"original")
        with self.assertRaises(OSError):
            linux_host.owner_key(self.root)
        self.root.chmod(0o755)
        with self.assertRaises(SystemExit):
            linux_host.owner_key(self.root)

    @unittest.skipUnless(importlib.util.find_spec("wasmtime"), "Requires Wasmtime")
    def test_tls_restart(self):
        crt, pem = self.root/"test.crt", self.root/"test.pem"
        subprocess.run(["openssl","req","-x509","-newkey","rsa:2048","-nodes","-days","1",
                        "-subj","/CN=localhost","-addext","subjectAltName=IP:127.0.0.1",
                        "-keyout",str(pem),"-out",str(crt)],check=True,stderr=subprocess.DEVNULL)
        ctx = ssl.create_default_context(cafile=str(crt))
        with socket.socket() as sock:
            sock.bind(("127.0.0.1",0))
            port = sock.getsockname()[1]
        env = dict(PATH=os.environ["PATH"], PYTHONPATH=os.getenv("PYTHONPATH",""),
                   STATE_DIRECTORY=str(self.root), AGENT_CERT=str(crt), AGENT_KEY=str(pem),
                   AGENT_PORT=str(port))
        cmd = [sys.executable, "-B", str(Path(linux_host.__file__).resolve())]

        def request(path, token="", body=None):
            client = http.client.HTTPSConnection("127.0.0.1",port,context=ctx,timeout=5)
            try:
                client.request("PUT" if body else "GET", path, body, {"Authorization":"Bearer "+token})
                response = client.getresponse()
                return response.status, response.read()
            finally:
                client.close()

        def start():
            proc = subprocess.Popen(cmd,env=env)
            self.addCleanup(stop,proc)
            for _ in range(100):
                self.assertIsNone(proc.poll())
                try:
                    self.assertEqual(request("/jobs/latest")[0],401)
                    return proc
                except ConnectionRefusedError:
                    time.sleep(0.05)
            self.fail("Host startup timed out")

        def stop(proc):
            if proc.poll() is None:
                proc.terminate()
                self.assertEqual(proc.wait(timeout=15),0)

        first = start()
        token = self.key.read_text()
        job = str(uuid.uuid4())
        spec = "حاسبة الخصم | السعر | النسبة | x*(1-y/100)"
        self.assertEqual(request("/projects/"+job,token,spec.encode())[0],202)
        for _ in range(200):
            code, data = request("/jobs/"+job,token)
            if code == 200:
                break
            time.sleep(0.05)
        self.assertEqual(code,200)
        digest = json.loads(data)["delivery"]["project_sha256"]
        path = "/artifacts/"+job+"/project.zip"
        code, archive = request(path,token)
        self.assertEqual(code,200)
        self.assertEqual(hashlib.sha256(archive).hexdigest(),digest)
        stop(first)
        start()
        self.assertEqual(request(path,"invalid")[0],401)
        self.assertEqual(request(path,token),(200,archive))
        self.assertEqual(json.loads(request("/jobs/latest",token)[1])["id"],job)
