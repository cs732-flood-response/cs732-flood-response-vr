#!/usr/bin/env bash
# macOS/Linux: start the ARIA backend (run from 03_AIBackend)
set -e
[ -d .venv ] || python3 -m venv .venv
source .venv/bin/activate
pip install -q -r requirements.txt
[ -f .env ] || { cp .env.example .env; echo "Created .env (mock mode)."; }
echo "Backend URL for the headset: http://$(hostname -I 2>/dev/null | awk '{print $1}'):8000"
uvicorn app.main:app --host 0.0.0.0 --port 8000
