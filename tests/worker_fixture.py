"""Keep a controlled working set resident and perform a short CPU task on request."""
import sys
import time

allocated = bytearray(int(sys.argv[1]) * 1048576)
for offset in range(0, len(allocated), 4096):
    allocated[offset] = 1
print("ready", flush=True)
for _ in sys.stdin:
    end = time.process_time() + 0.12
    while time.process_time() < end:
        pass
    print(1, flush=True)
