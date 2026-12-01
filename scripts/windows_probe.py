"""Throwaway probe for the Windows loop: start the tool server and the Codex engine and print what they answer."""

import json
import os
import shutil
import subprocess
import sys
import tempfile
import time


def talk(cmd, messages, env=None, wait=60):
    p = subprocess.Popen(cmd, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE, env=env, text=True,
                         encoding="utf-8")
    answers = []
    for message in messages:
        p.stdin.write(json.dumps(message) + "\n")
        p.stdin.flush()
        if "id" not in message:
            continue
        deadline = time.time() + wait
        while time.time() < deadline:
            line = p.stdout.readline()
            if not line:
                break
            try:
                got = json.loads(line)
            except ValueError:
                continue
            if got.get("id") == message["id"]:
                answers.append(got)
                break
    p.kill()
    err = p.stderr.read()[-2000:]
    return answers, err


def tools():
    exe = shutil.which("dighouse-tools")
    print("tool server:", exe)
    answers, err = talk([exe], [
        {"jsonrpc": "2.0", "id": 1, "method": "initialize",
         "params": {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "probe", "version": "0"}}},
        {"jsonrpc": "2.0", "method": "notifications/initialized"},
        {"jsonrpc": "2.0", "id": 2, "method": "tools/list"},
    ])
    for a in answers:
        if a.get("id") == 2:
            names = [t["name"] for t in a.get("result", {}).get("tools", [])]
            print(len(names), "tools:", ", ".join(names))
        else:
            print(json.dumps(a)[:400])
    if err:
        print("stderr:", err)


def engine():
    codex = shutil.which("codex")
    print("engine:", codex)
    home = tempfile.mkdtemp(prefix="codex-home-")
    env = {**os.environ, "CODEX_HOME": home}
    tools_exe = shutil.which("dighouse-tools").replace("\\", "/")
    cmd = [codex, "app-server", "-c", "features.memories=false",
           "-c", f'mcp_servers.dighouse.command="{tools_exe}"', "-c", "mcp_servers.dighouse.args=[]"]
    answers, err = talk(cmd, [
        {"id": 1, "method": "initialize", "params": {"clientInfo": {"name": "probe", "title": "Probe", "version": "0"},
                                                     "capabilities": {"experimentalApi": True}}},
        {"method": "initialized"},
        {"id": 2, "method": "account/read"},
        {"id": 3, "method": "thread/start", "params": {"cwd": home, "ephemeral": True, "approvalPolicy": "never",
                                                       "sandbox": "workspace-write"}},
        {"id": 4, "method": "mcpServerStatus/list", "params": {}},
    ])
    for a in answers:
        print(json.dumps(a)[:1500])
    if err:
        print("stderr:", err)


if __name__ == "__main__":
    {"tools": tools, "engine": engine}[sys.argv[1]]()
