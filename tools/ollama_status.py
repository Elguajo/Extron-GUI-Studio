"""Report whether the local Ollama server can draft Studio community text. Read-only. Python 3.10+.

Run directly or as the Claude Code SessionStart hook: prints one line for the session context.
It never starts a server, pulls a model or contacts anything but 127.0.0.1.
"""

import json
import sys
from urllib.request import ProxyHandler, Request, build_opener

PORT = 11434
MODEL = "qwen3:8b"


def status(port=PORT, model=MODEL, timeout=2):
    try:
        request = Request(f"http://127.0.0.1:{port}/api/tags")
        with build_opener(ProxyHandler({})).open(request, timeout=timeout) as response:
            models = json.load(response).get("models", [])
    except (OSError, ValueError) as error:
        return False, f"Ollama: no answer on 127.0.0.1:{port} ({type(error).__name__}). Draft community text yourself and say so."
    local = sorted(m["name"] for m in models if not m.get("remote_host") and not m.get("remote_model"))
    if model in local:
        return True, f"Ollama: {model} ready on 127.0.0.1:{port}. Draft community text with the studio-community skill, then review it."
    return False, f"Ollama: running on 127.0.0.1:{port}, but {model} is missing (local: {', '.join(local) or 'none'}). Do not pull models without permission."


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    print(status()[1])
