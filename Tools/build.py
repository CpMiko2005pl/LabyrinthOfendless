"""Headless Windows build for Labyrinth of Endless.

Run at night, with the Unity Editor CLOSED:

    python Tools/build.py [--output Builds/Windows/LabyrinthOfEndless.exe]

The script refuses to run while the Editor holds the project lock
(Temp/UnityLockfile exists, or a fresh agent lock in Logs/), because a batch
build and the open Editor would fight over the same project. It builds the scenes and PlayerSettings from the project itself
(-buildWindows64Player), writes Logs/build-last.log and prints a short summary.
Exit code 0 means the player executable was produced.
"""
import json
import os
import subprocess
import sys
import time

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_EDITOR = r"C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe"
DEFAULT_OUTPUT = os.path.join("Builds", "Windows", "LabyrinthOfEndless.exe")
LOG_FILE = os.path.join(PROJECT, "Logs", "build-last.log")
AGENT_LOCK = os.path.join(PROJECT, "Logs", "agent-editor-lock.json")
UNITY_LOCK = os.path.join(PROJECT, "Temp", "UnityLockfile")


def editor_path():
    exe = os.environ.get("UNITY_EDITOR") or DEFAULT_EDITOR
    return exe if os.path.isfile(exe) else None


def refusal_reason():
    if os.path.isfile(UNITY_LOCK):
        return "the Editor holds the project lock (Temp/UnityLockfile exists); close the Editor first"
    try:
        with open(AGENT_LOCK, encoding="utf-8") as handle:
            lock = json.load(handle)
        if time.time() - float(lock.get("since", 0)) < 45 * 60:
            return "agent '%s' holds the Editor (%s); wait for it to finish" % (
                lock.get("owner"), lock.get("what"))
    except (OSError, ValueError):
        pass
    return None


def main(argv):
    output = DEFAULT_OUTPUT
    args = list(argv)
    if any(a in ("-h", "--help", "help") for a in args):
        print(__doc__)
        return 0
    if "--output" in args:
        at = args.index("--output")
        if at + 1 >= len(args):
            print("FAILED: --output needs a path")
            return 1
        output = args[at + 1]
        del args[at:at + 2]
    if args:
        print("FAILED: unknown arguments: " + " ".join(args))
        return 1

    reason = refusal_reason()
    if reason:
        print("REFUSED: " + reason)
        return 1

    exe = editor_path()
    if exe is None:
        print("FAILED: Unity editor not found (set UNITY_EDITOR to Unity.exe)")
        return 1

    target = output if os.path.isabs(output) else os.path.join(PROJECT, output)
    os.makedirs(os.path.dirname(target), exist_ok=True)
    os.makedirs(os.path.dirname(LOG_FILE), exist_ok=True)
    cmd = [exe, "-batchmode", "-quit", "-projectPath", PROJECT,
           "-buildWindows64Player", target, "-logFile", LOG_FILE]
    print("building: " + target)
    started = time.time()
    done = subprocess.run(cmd, cwd=PROJECT)
    minutes = (time.time() - started) / 60.0
    built = os.path.isfile(target)
    size_mb = os.path.getsize(target) / 1e6 if built else 0.0
    errors = []
    try:
        with open(LOG_FILE, encoding="utf-8", errors="replace") as handle:
            for line in handle:
                if "error" in line.lower() or "FAILED" in line:
                    errors.append(line.strip()[:200])
    except OSError:
        pass
    print("build: exit=%d, %.1f min, exe=%s (%.1f MB), log=Logs/build-last.log" % (
        done.returncode, minutes, "yes" if built else "no", size_mb))
    for line in errors[-10:]:
        print("  " + line)
    return 0 if (done.returncode == 0 and built) else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
