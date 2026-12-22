#!/usr/bin/env python3
"""usage: repro.py <simulator-udid> <pause-in-seconds>

Opens the toolkit's save picker, cancels the save, and pauses iOS's picker process as soon as it starts, the way an overloaded device does.
Exit code: 0 = iOS loaded the picker's inner view controller while the picker was still there, 1 = only after the picker was freed (the bug).
"""
import ctypes, os, re, signal, subprocess, sys, threading, time

APP = "com.codetraveler.pickerrepro"
udid, pause = sys.argv[1], float(sys.argv[2])
libproc = ctypes.CDLL("/usr/lib/libproc.dylib")


def children(parent):
    pids = (ctypes.c_int * 4096)()
    count = libproc.proc_listchildpids(parent, pids, ctypes.sizeof(pids))
    return list(pids[:max(count, 0)])


def path(pid):
    buffer = ctypes.create_string_buffer(4096)
    libproc.proc_pidpath(pid, buffer, ctypes.sizeof(buffer))
    return buffer.value.decode(errors="replace")


def find_picker_process(simulator, seconds):
    end = time.time() + seconds
    while time.time() < end:
        for pid in children(simulator):
            if "DocumentManagerUICore" in path(pid):
                return pid
        time.sleep(0.001)
    return None


lines = []


def report(message):
    now = time.time()
    lines.append(f"{time.strftime('%H:%M:%S', time.gmtime(now))}.{int(now * 1000) % 1000:03d} {message}")
    print(lines[-1], flush=True)


simulator = int(subprocess.run(["pgrep", "-f", f"launchd_sim.*{udid}"], capture_output=True, text=True, check=True).stdout.split()[0])
subprocess.run(["xcrun", "simctl", "terminate", udid, APP], capture_output=True)
while (old := find_picker_process(simulator, 0.05)) is not None:
    os.kill(old, signal.SIGKILL)

app = subprocess.Popen(["xcrun", "simctl", "launch", "--console", udid, APP], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                       errors="replace", env={**os.environ, "SIMCTL_CHILD_REPRO_AUTORUN": "1"})
opened, done = threading.Event(), threading.Event()


def read_app_output():
    for line in app.stdout:
        if match := re.search(r"REPRO (\S+) (.*)", line):
            lines.append(match[0][6:])
            print(lines[-1], flush=True)
            if "OPENING" in line:
                opened.set()
            if "DONE" in line:
                break
        elif "Terminating app" in line:
            lines.append(line.strip())
            print(lines[-1], flush=True)
    done.set()


threading.Thread(target=read_app_output, daemon=True).start()
if not opened.wait(300):
    sys.exit("The app did not open the picker.")

if pause > 0:
    service = find_picker_process(simulator, 60)
    if service is None:
        sys.exit("The picker process did not start.")
    os.kill(service, signal.SIGSTOP)
    report("PICKER PROCESS PAUSED")
    time.sleep(pause)
    report("PICKER PROCESS RESUMED")
    os.kill(service, signal.SIGCONT)

done.wait(120)
subprocess.run(["xcrun", "simctl", "terminate", udid, APP], capture_output=True)

after_opening = lines[next(i for i, line in enumerate(lines) if "OPENING" in line):]
loaded = next((i for i, line in enumerate(after_opening) if "INNER LOADED" in line), None)
freed = next((i for i, line in enumerate(after_opening) if "PICKER FREED" in line), len(after_opening))
if loaded is None:
    sys.exit("INCONCLUSIVE: iOS never loaded the inner view controller.")
if loaded > freed:
    print("BUG: iOS loaded the inner view controller after the toolkit had released the picker.")
    sys.exit(1)
print("OK: iOS loaded the inner view controller while the picker was still there.")
