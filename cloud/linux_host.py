"""Single-owner Linux host. Keep the listener on loopback behind an HTTPS gateway."""
import os
from pathlib import Path
import re
import secrets
import signal
import stat
import threading

import agent
from owner_runtime import exclusive


def owner_key(root):
    root.mkdir(mode=0o700, parents=True, exist_ok=True)
    info = root.lstat()
    if not stat.S_ISDIR(info.st_mode) or info.st_uid != os.getuid() or info.st_mode & 0o077:
        raise SystemExit("Private state directory required")
    path = root / "owner.key"
    try:
        fd = os.open(path, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o600)
    except FileExistsError:
        pass
    else:
        with os.fdopen(fd, "w") as stream:
            stream.write(secrets.token_urlsafe(36))
            stream.flush()
            os.fsync(stream.fileno())
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    try:
        info = os.fstat(fd)
        if (not stat.S_ISREG(info.st_mode) or info.st_uid != os.getuid()
                or info.st_mode & 0o077 or info.st_nlink != 1):
            raise SystemExit("Private key file required")
        token = os.read(fd, 130).rstrip(b"\n")
    finally:
        os.close(fd)
    if not re.fullmatch(rb"[A-Za-z0-9_-]{32,128}", token):
        raise SystemExit("Invalid owner key")
    return token.decode("ascii")


def main():
    os.umask(0o077)
    root = Path(os.environ["STATE_DIRECTORY"])
    if not root.is_absolute():
        raise SystemExit("Absolute state directory required")
    agent.TOKEN = owner_key(root)
    agent.DB = str(root / "jobs.sqlite")
    port = int(os.getenv("AGENT_PORT", "8787"))
    with exclusive(root), agent.create_server(port) as server:
        agent.init()
        stopping = threading.Event()

        def stop(*_):
            stopping.set()
            agent.wake.set()

        def work():
            while not stopping.is_set():
                agent.wake.clear()
                if not agent.process():
                    agent.wake.wait(5)

        signal.signal(signal.SIGTERM, stop)
        signal.signal(signal.SIGINT, stop)
        server.timeout = 0.5
        worker = threading.Thread(target=work)
        worker.start()
        try:
            while worker.is_alive() and not stopping.is_set():
                server.handle_request()
            if not stopping.is_set():
                raise SystemExit("Worker stopped unexpectedly")
        finally:
            stop()
            worker.join()


if __name__ == "__main__":
    main()
