"""Short, token-cheap wrappers around the Unity CLI for agents.

Run from anywhere:  python Tools/unity.py <command>

  check              import new files, wait for the compile, print errors
  test [filter]      run EditMode tests (optionally filtered), print a summary
  smoke              run the PlayMode tests (the game smoke test), print a summary
  play | stop        enter / leave Play Mode (play refuses if it is already on)
  shot <name> [w h]  save the Game view to Screenshots/<name>.png (960x540)
  run <file.cs>      run an editor script (unity command script eval --file), but
                     only when the Editor is free or the Play session is yours;
                     use this instead of calling the Unity CLI directly, so a
                     script never lands in another agent's Play or test run
  march [regions] [speed]
                     march test through the regions (default 2) at the speed
                     (default 6 m/s): enters Play if needed, starts
                     WorldMarchMenu.Run, waits for Logs/world-march-last.txt
                     (20 min at most), stops Play and prints the summary
  status             one line with the editor state
  open              start the Editor on this project if it is not running
                     (for example after a crash) and turn auto tick on

Several agents share one Editor. Add  --as <name>  to every call (for example
--as gpt1). Play Mode and test runs belong to the agent that started them:
others get BUSY from check, test, smoke, play and stop until it is over, and
should keep editing and try again in a minute. A Play session is meant to
last 3 minutes; one that another agent has held for more than 8 is treated as
abandoned and stopped by the next agent that needs the Editor.

Exit code 0 means success; 1 means errors, failed tests or a busy editor.
"""
import json
import os
import shutil
import subprocess
import sys
import time

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CLI_DIR = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Unity", "bin")
MAX_LINES = 25
LOCK_FILE = os.path.join(PROJECT, "Logs", "agent-editor-lock.json")
LOCK_LIFE = {"play": 45 * 60, "test": 15 * 60, "smoke": 10 * 60, "march": 30 * 60}
MARCH_REPORT = os.path.join(PROJECT, "Logs", "world-march-last.txt")
MARCH_WAIT = 20 * 60
PLAY_LIMIT_MINUTES = 8.0
MARCH_SUMMARY = ("[WorldMarch]", "ERROR", "frames ", "world work", "props:", "fragments:",
                 "regions generated", "walker:", "managed memory")
AGENT = os.environ.get("UNITY_AGENT", "anon")


def read_lock():
    """Return the live lock as a dict (owner, what, since) or None."""
    try:
        with open(LOCK_FILE, encoding="utf-8") as handle:
            lock = json.load(handle)
    except (OSError, ValueError):
        return None
    age = time.time() - float(lock.get("since", 0))
    if age > LOCK_LIFE.get(lock.get("what"), 600):
        return None
    lock["minutes"] = age / 60.0
    return lock


def write_lock(what):
    os.makedirs(os.path.dirname(LOCK_FILE), exist_ok=True)
    with open(LOCK_FILE, "w", encoding="utf-8") as handle:
        json.dump({"owner": AGENT, "what": what, "since": time.time()}, handle)


def take_lock(what):
    """Take the Editor for this agent; False when another agent got there first.

    Two agents can pass the busy check in the same second. The file is created
    exclusively and read back after a moment, so only one of them keeps it.
    """
    os.makedirs(os.path.dirname(LOCK_FILE), exist_ok=True)
    live = read_lock()
    if live and live.get("owner") != AGENT:
        return False
    try:
        os.remove(LOCK_FILE)  # a leftover that expired, or our own
    except OSError:
        pass
    try:
        handle = os.open(LOCK_FILE, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
    except OSError:
        return False
    with os.fdopen(handle, "w", encoding="utf-8") as stream:
        json.dump({"owner": AGENT, "what": what, "since": time.time()}, stream)
    time.sleep(0.4)
    live = read_lock()
    return bool(live) and live.get("owner") == AGENT


def refuse_race():
    print("BUSY: another agent took the Editor in the same second; try again in a minute")
    return 1


def remove_file(path):
    """Delete a shared file; Windows refuses while another agent is reading it, so try again."""
    for _ in range(40):
        try:
            os.remove(path)
            return
        except FileNotFoundError:
            return
        except OSError:
            time.sleep(0.05)


def clear_lock():
    remove_file(LOCK_FILE)


def busy_with_other(play_mode):
    """Describe who else holds the Editor, or return '' when it is free for this agent."""
    lock = read_lock()
    if lock and lock.get("what") == "play" and play_mode == "stopped" and lock["minutes"] > 1.0:
        clear_lock()  # Play Mode ended some other way; the lock is a leftover.
        lock = None
    if (lock and lock.get("what") == "play" and lock.get("owner") != AGENT
            and lock["minutes"] > PLAY_LIMIT_MINUTES):
        # Its agent died or forgot it: free the Editor instead of making everyone wait.
        print("NOTE: stopping the Play session '%s' left running for %.0f min" % (
            lock.get("owner"), lock["minutes"]))
        run("editor.playmode", "stop")
        for _ in range(40):
            time.sleep(1.0)
            if status().get("playMode") == "stopped":
                break
        clear_lock()
        return ""
    if lock and lock.get("owner") != AGENT:
        return "'%s' has been running %s for %.0f min" % (
            lock.get("owner"), lock.get("what"), lock["minutes"])
    if not lock and play_mode != "stopped" and AGENT != "anon":
        return "Play Mode is '%s', started outside this tool (another agent or the user)" % play_mode
    return ""


PAUSE_FILE = os.path.join(os.path.dirname(LOCK_FILE), "agent-pause.txt")  # the coordinator stops everyone
QUEUE_DIR = os.path.join(os.path.dirname(LOCK_FILE), "agent-editor-queue")
QUEUE_WAIT = 75.0      # seconds one command waits for its turn before it says BUSY
QUEUE_GAP = 45.0       # an agent that asks again within this time keeps its place
QUEUE_RUNNING = 300.0  # a command that started keeps the others waiting this long at most
QUEUED = ("check", "test", "smoke", "play", "march", "run")


def ticket_path(agent):
    return os.path.join(QUEUE_DIR, "".join(c if c.isalnum() else "_" for c in agent) + ".json")


def write_ticket(since, running):
    os.makedirs(QUEUE_DIR, exist_ok=True)
    temporary = ticket_path(AGENT) + ".tmp"
    with open(temporary, "w", encoding="utf-8") as stream:
        json.dump({"owner": AGENT, "since": since, "seen": time.time(), "running": running}, stream)
    for _ in range(40):
        try:
            os.replace(temporary, ticket_path(AGENT))
            return
        except PermissionError:
            time.sleep(0.05)  # another agent is reading it


def drop_ticket():
    remove_file(ticket_path(AGENT))


def read_tickets():
    """Live tickets, the longest waiting first."""
    tickets = []
    try:
        names = os.listdir(QUEUE_DIR)
    except OSError:
        return tickets
    for name in names:
        if not name.endswith(".json"):
            continue
        try:
            with open(os.path.join(QUEUE_DIR, name), encoding="utf-8") as stream:
                ticket = json.load(stream)
            age = time.time() - ticket["seen"]
            if age < (QUEUE_RUNNING if ticket.get("running") else QUEUE_GAP):
                tickets.append(ticket)
        except (OSError, ValueError, KeyError):
            continue
    return sorted(tickets, key=lambda t: (not t.get("running"), t["since"], t["owner"]))


def wait_turn():
    """Stand in line for the Editor; '' when it is this agent's turn, else who is in front."""
    lock = read_lock()
    if lock and lock.get("owner") == AGENT:
        return ""  # inside our own session
    since = time.time()
    for ticket in read_tickets():
        if ticket["owner"] == AGENT:
            since = ticket["since"]
    deadline = time.time() + QUEUE_WAIT
    while True:
        write_ticket(since, False)
        front = ""
        for ticket in read_tickets():
            if ticket["owner"] == AGENT:
                break
            front = front or ticket["owner"]
        if not front:
            front = busy_with_other_quick()
            if not front:
                write_ticket(since, True)
                return ""
        if time.time() > deadline:
            return front
        time.sleep(2.0)


def busy_with_other_quick():
    """Ask the Editor only when no live lock already answers the question."""
    lock = read_lock()
    if lock and lock.get("owner") != AGENT and not (
            lock.get("what") == "play" and lock["minutes"] > 1.0):
        return "'%s' is running %s" % (lock.get("owner"), lock.get("what"))
    return busy_with_other(status().get("playMode"))


def cli():
    exe = shutil.which("unity") or os.path.join(CLI_DIR, "unity.exe")
    if not os.path.isfile(exe):
        sys.exit("Unity CLI not found. Expected it in " + CLI_DIR)
    return exe


def run(*args, timeout=600):
    """Run `unity command <args> --result-only` and return parsed JSON or raw text."""
    cmd = [cli(), "command", *args, "--result-only"]
    done = subprocess.run(cmd, cwd=PROJECT, capture_output=True, text=True,
                          encoding="utf-8", errors="replace", timeout=timeout)
    out = (done.stdout or "").strip()
    try:
        return json.loads(out)
    except ValueError:
        return {"_raw": (out + "\n" + (done.stderr or "")).strip()}


def status():
    return run("editor", "status", timeout=60)


def wait_ready(limit=300):
    """Wait until the editor has finished importing and compiling."""
    quiet = 0
    start = time.time()
    while time.time() - start < limit:
        state = status()
        busy = (state.get("status") != "ready" or state.get("compiling")
                or state.get("domainReloadInProgress"))
        quiet = 0 if busy else quiet + 1
        if quiet >= 2:
            return True
        time.sleep(1.5)
    return False


def first_line(entry):
    text = entry.get("message") or entry.get("text") or entry.get("condition") or str(entry)
    return text.strip().splitlines()[0][:220] if text.strip() else ""


def console_mark():
    """Remember where the console is now, so later reads can skip older entries."""
    data = run("console", "status", timeout=60)
    return data.get("cursor"), data.get("session")


def print_errors(mark=None):
    """Print error lines; with a mark, only those logged after it. Returns (compile failed, count)."""
    args = ["console", "get", "--level", "error"]
    if mark and mark[0] is not None and mark[1]:
        args += ["--since", str(mark[0]), "--since-session", str(mark[1])]
    data = run(*args, timeout=60)
    truth = data.get("groundTruth", {})
    seen = []
    for entry in data.get("entries", []):
        line = first_line(entry)
        if line and line not in seen:
            seen.append(line)
    for line in seen[:MAX_LINES]:
        print("  " + line)
    if len(seen) > MAX_LINES:
        print("  ... and %d more" % (len(seen) - MAX_LINES))
    return truth.get("compilationFailed", False), len(seen)


def print_last_compile_errors():
    """Print the compiler errors listed last in the Editor log."""
    log = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Unity", "Editor", "Editor.log")
    try:
        with open(log, "rb") as stream:
            stream.seek(0, os.SEEK_END)
            stream.seek(max(0, stream.tell() - 400000))
            lines = stream.read().decode("utf-8", "replace").splitlines()
    except OSError:
        return
    last = []
    for line in reversed(lines):
        if "): error CS" in line:
            if line in last:
                break  # the log repeats the list, one copy is enough
            last.append(line)
    for line in reversed(last[:MAX_LINES]):
        print("  " + line.strip())


def cmd_check():
    other = busy_with_other(status().get("playMode"))
    if other:
        print("BUSY: %s. Nothing was refreshed or compiled; keep editing and run check again in a minute" % other)
        return 1
    mark = console_mark()
    run("asset", "refresh")
    if not wait_ready():
        print("TIMEOUT: the editor is still busy")
        return 1
    if run("console", "status", timeout=60).get("groundTruth", {}).get("compilationFailed"):
        _, errors = print_errors(mark)
        if not errors:
            # Nothing was recompiled just now: show the last compilation, not the whole console,
            # which still holds errors that were fixed long ago.
            print_last_compile_errors()
        print("COMPILE FAILED (files written since then are not compiled yet if they are not listed)")
        return 1
    # Errors already in the console before this check belong to earlier runs, so they are skipped.
    _, errors = print_errors(mark)
    print("OK: compiled" + ("" if not errors else ", but %s new console errors" % errors))
    return 1 if errors else 0


def find_number(data, names):
    """Depth-first search for the first numeric value stored under one of the names."""
    if isinstance(data, dict):
        for key, value in data.items():
            if key.lower() in names and isinstance(value, (int, float)):
                return value
        for value in data.values():
            found = find_number(value, names)
            if found is not None:
                return found
    elif isinstance(data, list):
        for value in data:
            found = find_number(value, names)
            if found is not None:
                return found
    return None


def failed_tests(data, out):
    if isinstance(data, dict):
        state = str(data.get("result") or data.get("status") or data.get("outcome") or "").lower()
        name = data.get("fullName") or data.get("name")
        if name and state.startswith("fail") and not any(
                isinstance(v, list) and v for v in data.values()):
            message = str(data.get("message") or "").strip().splitlines()
            out.append("%s: %s" % (name, message[0][:200] if message else ""))
        for value in data.values():
            failed_tests(value, out)
    elif isinstance(data, list):
        for value in data:
            failed_tests(value, out)


def cmd_test(filter_text):
    mode = status().get("playMode")
    other = busy_with_other(mode)
    if mode != "stopped" or other:
        print("BUSY: %s; EditMode tests cannot run now, try again in a minute" % (
            other or "Play Mode is '%s'" % mode))
        return 1
    args = ["test", "run", "--mode", "editor"]
    if filter_text:
        args += ["--filter", filter_text]
    if not take_lock("test"):
        return refuse_race()
    try:
        data = run(*args, timeout=900)
    finally:
        clear_lock()
    if isinstance(data, dict) and "_raw" in data:
        print(data["_raw"][-1500:])
        return 1
    if isinstance(data, list) and all(isinstance(t, dict) and "status" in t for t in data):
        bad = [t for t in data if str(t.get("status")).lower() not in ("passed", "skipped", "ignored")]
        for test in bad[:MAX_LINES]:
            message = str(test.get("message") or "").strip().splitlines()
            print("  %s %s: %s" % (str(test.get("status")).upper(), test.get("fullName"),
                                   message[0][:200] if message else ""))
        seconds = sum(t.get("duration") or 0 for t in data)
        print("tests: %d passed, %d not passed, %d total, %.1f s" % (
            len(data) - len(bad), len(bad), len(data), seconds))
        if not data:
            print("NO TESTS matched the filter")
        return 1 if (bad or not data) else 0
    passed = find_number(data, {"passed", "passcount", "passedcount"})
    failed = find_number(data, {"failed", "failcount", "failedcount"})
    total = find_number(data, {"total", "testcount", "totalcount"})
    failures = []
    failed_tests(data, failures)
    for line in failures[:MAX_LINES]:
        print("  FAIL " + line)
    if passed is None and failed is None:
        print(json.dumps(data)[:1500])
        return 1 if failures else 0
    print("tests: %s passed, %s failed, %s total" % (passed, failed or 0, total))
    return 1 if (failed or failures) else 0


def cmd_smoke():
    mode = status().get("playMode")
    other = busy_with_other(mode)
    if mode != "stopped" or other:
        print("BUSY: %s; PlayMode tests cannot run now, try again in a minute" % (
            other or "Play Mode is '%s'" % mode))
        return 1
    if not take_lock("smoke"):
        return refuse_race()
    try:
        return run_smoke()
    finally:
        clear_lock()


def run_smoke():
    started = run("test", "run", "--mode", "playmode", "--async-tests", "true", timeout=120)
    operation = started.get("operation", {}) if isinstance(started, dict) else {}
    op_id = operation.get("id") or (started.get("id") if isinstance(started, dict) else None)
    if not op_id:
        print("FAILED to start: " + json.dumps(started)[:400])
        return 1
    data = {}
    for _ in range(120):
        time.sleep(2.0)
        data = run("test", "status", "--id", str(op_id), "--detail", "failures", timeout=60)
        state = str(find_text(data, "status") or "").lower()
        if state in ("completed", "failed", "cancelled", "canceled"):
            break
    else:
        print("TIMEOUT: PlayMode tests did not finish")
        return 1
    passed = find_number(data, {"passed", "passcount", "passedcount"})
    failed = find_number(data, {"failed", "failcount", "failedcount"})
    total = find_number(data, {"total", "testcount", "totalcount"})
    failures = []
    failed_tests(data, failures)
    for line in failures[:MAX_LINES]:
        print("  FAIL " + line)
    if passed is None and failed is None:
        print(json.dumps(data)[:900])
        return 1
    print("smoke: %s passed, %s failed, %s total" % (passed, failed or 0, total))
    return 1 if (failed or failures) else 0


def find_text(data, name):
    """Breadth-first search for the first string stored under the given key."""
    queue = [data]
    while queue:
        item = queue.pop(0)
        if isinstance(item, dict):
            value = item.get(name)
            if isinstance(value, str):
                return value
            queue.extend(item.values())
        elif isinstance(item, list):
            queue.extend(item)
    return None


def cmd_play():
    state = status()
    other = busy_with_other(state.get("playMode"))
    if state.get("playMode") != "stopped" or other:
        print("BUSY: %s; try again in a minute" % (
            other or "Play Mode is already '%s'" % state.get("playMode")))
        return 1
    if not take_lock("play"):
        return refuse_race()
    run("editor.playmode", "start")
    for _ in range(40):
        time.sleep(1.5)
        state = status()
        if state.get("playMode") == "playing" and state.get("status") in ("ready", "playing"):
            print("OK: playing")
            return 0
    clear_lock()
    print("TIMEOUT: Play Mode did not start (playMode=%s)" % state.get("playMode"))
    return 1


def cmd_stop(force):
    lock = read_lock()
    if lock and lock.get("owner") != AGENT and not force:
        print("BUSY: '%s' has been running %s for %.0f min; not stopped. Wait for it; "
              "stop --force is only for a session that is clearly abandoned" % (
                  lock.get("owner"), lock.get("what"), lock["minutes"]))
        return 1
    run("editor.playmode", "stop")
    for _ in range(40):
        time.sleep(1.0)
        if status().get("playMode") == "stopped":
            clear_lock()
            print("OK: stopped")
            return 0
    print("TIMEOUT: Play Mode did not stop")
    return 1


def report_stamp():
    try:
        return os.path.getmtime(MARCH_REPORT)
    except OSError:
        return None


def cmd_march(regions, speed):
    """Run WorldMarch in Play Mode under the 'march' lock and print the report's summary."""
    state = status()
    other = busy_with_other(state.get("playMode"))
    if other:
        print("BUSY: %s; the march was not started, try again in a minute" % other)
        return 1
    if state.get("status") not in ("ready", "playing") or state.get("compiling"):
        print("BUSY: the editor is '%s' (compiling=%s); try again in a minute" % (
            state.get("status"), state.get("compiling")))
        return 1
    if not take_lock("march"):
        return refuse_race()
    before = report_stamp()
    started = time.time()
    try:
        if state.get("playMode") != "playing":
            run("editor.playmode", "start")
            for _ in range(80):
                time.sleep(1.5)
                state = status()
                if state.get("playMode") == "playing" and state.get("status") in ("ready", "playing"):
                    break
            else:
                print("TIMEOUT: Play Mode did not start (playMode=%s)" % state.get("playMode"))
                return 1
        # Play is on, so WorldMarchMenu.Run only schedules the march and does not enter Play again.
        answer = run("script", "eval", "--code",
                     "return LabyrinthOfEndless.Editor.WorldMarchMenu.Run(%sf, %d);" % (speed, regions),
                     timeout=120)
        print("march: %s" % (answer.get("_raw") if isinstance(answer, dict) else answer))
        last_check = time.time()
        while time.time() - started < MARCH_WAIT:
            time.sleep(5.0)
            stamp = report_stamp()
            if stamp is not None and stamp != before and stamp >= started:
                time.sleep(1.0)  # let the writer finish the file
                break
            if time.time() - last_check > 60.0:
                last_check = time.time()
                if status().get("playMode") != "playing":
                    print("ERROR: Play Mode ended before the report was written")
                    return 1
        else:
            print("TIMEOUT: no report after %d min; asking the march to stop and report" % (MARCH_WAIT // 60))
            run("script", "eval", "--code",
                "LabyrinthOfEndless.Editor.WorldMarchMenu.Stop(); return 0;", timeout=120)
            time.sleep(5.0)
        stamp = report_stamp()
        if stamp is None or stamp == before:
            print("FAILED: Logs/world-march-last.txt was not rewritten")
            return 1
        with open(MARCH_REPORT, encoding="utf-8", errors="replace") as handle:
            lines = handle.read().splitlines()
        failed = False
        for line in lines:
            if line.startswith(MARCH_SUMMARY):
                print(line[:400])
                failed = failed or line.startswith("ERROR")
        print("report: Logs/world-march-last.txt (%.1f min)" % ((time.time() - started) / 60.0))
        return 1 if failed else 0
    finally:
        try:
            if status().get("playMode") != "stopped":
                run("editor.playmode", "stop")
                for _ in range(40):
                    time.sleep(1.0)
                    if status().get("playMode") == "stopped":
                        break
        finally:
            clear_lock()


def cmd_shot(name, width, height):
    folder = os.path.join(PROJECT, "Screenshots")
    os.makedirs(folder, exist_ok=True)
    relative = "Screenshots/%s.png" % name
    data = run("capture", "game_view", "--width", str(width), "--height", str(height),
               "--output-path", relative, timeout=120)
    path = os.path.join(PROJECT, relative)
    if os.path.isfile(path) and os.path.getsize(path) > 0:
        print("OK: " + path.replace("\\", "/"))
        return 0
    print("FAILED: " + json.dumps(data)[:400])
    return 1


def cmd_run(path):
    """Run an editor script only when it cannot land in another agent's session."""
    full = path if os.path.isabs(path) else os.path.join(PROJECT, path)
    if not os.path.isfile(full):
        print("FAILED: no such script: " + path)
        return 1
    state = status()
    other = busy_with_other(state.get("playMode"))
    if other:
        print("BUSY: %s; the script was not run, try again in a minute" % other)
        return 1
    relative = os.path.relpath(full, PROJECT).replace("\\", "/")
    data = run("script", "eval", "--file", relative, timeout=120)
    text = data.get("_raw") if isinstance(data, dict) and "_raw" in data else json.dumps(
        data, ensure_ascii=False)
    print((text or "")[:4000])
    failed = isinstance(data, dict) and (data.get("success") is False or "error" in data)
    return 1 if failed else 0


def cmd_open():
    state = status()
    if state.get("status") != "ready":
        done = subprocess.run([cli(), "open", PROJECT, "--until-ready"], cwd=PROJECT,
                              capture_output=True, text=True, encoding="utf-8",
                              errors="replace", timeout=900)
        if done.returncode != 0:
            print("FAILED to open the Editor: " + ((done.stdout or "") + (done.stderr or ""))[-400:])
            return 1
    run("editor", "set_auto_tick", "--enabled", "true", timeout=60)
    return cmd_status()


def cmd_status():
    state = status()
    lock = read_lock()
    held = "-" if not lock else "%s:%s:%.0fmin" % (lock.get("owner"), lock.get("what"), lock["minutes"])
    print("status=%s compiling=%s playMode=%s autoTick=%s heldBy=%s" % (
        state.get("status"), state.get("compiling"), state.get("playMode"), state.get("autoTick"), held))
    return 0


def main(argv):
    global AGENT
    argv = list(argv)
    if "--as" in argv:
        at = argv.index("--as")
        if at + 1 < len(argv):
            AGENT = argv[at + 1]
        del argv[at:at + 2]
    force = "--force" in argv
    argv = [a for a in argv if a != "--force"]
    if not argv or any(a in ("-h", "--help", "help") for a in argv):
        print(__doc__)
        return 0
    command, rest = argv[0], argv[1:]
    if command in QUEUED and AGENT != "claude" and os.path.exists(PAUSE_FILE):
        with open(PAUSE_FILE, encoding="utf-8") as stream:
            print(stream.read().strip())
        return 1
    if command not in QUEUED:
        return dispatch(command, rest, force)
    front = wait_turn()
    if front:
        waiting = [t["owner"] for t in read_tickets()]
        place = waiting.index(AGENT) + 1 if AGENT in waiting else len(waiting) + 1
        print("BUSY: %s; you are number %d in line and keep your place if you ask again within %d s"
              % (front, place, int(QUEUE_GAP)))
        return 1
    try:
        return dispatch(command, rest, force)
    finally:
        drop_ticket()


def dispatch(command, rest, force):
    if command == "check":
        return cmd_check()
    if command == "test":
        return cmd_test(rest[0] if rest else "")
    if command == "smoke":
        return cmd_smoke()
    if command == "play":
        return cmd_play()
    if command == "stop":
        return cmd_stop(force)
    if command == "shot" and rest:
        width = int(rest[1]) if len(rest) > 2 else 960
        height = int(rest[2]) if len(rest) > 2 else 540
        return cmd_shot(rest[0], width, height)
    if command == "march":
        regions = int(rest[0]) if rest else 2
        speed = float(rest[1]) if len(rest) > 1 else 6.0
        return cmd_march(regions, speed)
    if command == "run" and rest:
        return cmd_run(rest[0])
    if command == "status":
        return cmd_status()
    if command == "open":
        return cmd_open()
    print(__doc__)
    return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
