"""python -I tools/close_test_game.py [PID]
Closes a Lethal Company copy started by tools/measure.sh, and only that: the process must be "Lethal Company.exe" AND its
command line must name the MP-LazyCos test profile. Never closes her own games. Without a PID it lists matching copies."""
import json, subprocess, sys

ps = ("Get-CimInstance Win32_Process -Filter \"Name='Lethal Company.exe'\" | "
      "Select-Object ProcessId, CommandLine | ConvertTo-Json -Compress")
out = subprocess.run(["powershell", "-NoProfile", "-Command", ps], capture_output=True, text=True).stdout.strip()
procs = json.loads(out) if out else []
if isinstance(procs, dict): procs = [procs]
ours = {p["ProcessId"]: p["CommandLine"] or "" for p in procs if "MP-LazyCos" in (p["CommandLine"] or "")}
if len(sys.argv) < 2:
    for pid, cl in ours.items(): print(pid, cl[:160])
    sys.exit(0)
pid = int(sys.argv[1])
if pid not in ours: sys.exit(f"PID {pid} is not a test copy started with the MP-LazyCos profile: not closing it")
r = subprocess.run(["taskkill", "/PID", str(pid), "/T", "/F"], capture_output=True, text=True)
print(r.stdout.strip() or r.stderr.strip())
