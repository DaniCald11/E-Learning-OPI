"""Wait for functional local readiness, failing with a bounded timeout."""
import time
import urllib.request
from pathlib import Path
port_file = Path(__file__).resolve().parents[1] / '.data/api-port'
port = int(port_file.read_text().strip()) if port_file.exists() else 5080
for url in [f'http://127.0.0.1:{port}/api/v1/health', 'http://127.0.0.1:5173/']:
    deadline = time.monotonic() + 60
    while True:
        try:
            with urllib.request.urlopen(url, timeout=2) as response:
                if response.status == 200:
                    break
        except (OSError, ValueError):
            pass
        if time.monotonic() >= deadline:
            raise SystemExit('Development service readiness failed: ' + url)
        time.sleep(0.5)
print('API/SQL and frontend ready.')
