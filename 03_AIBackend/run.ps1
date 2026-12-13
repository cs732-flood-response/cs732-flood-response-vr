# Starts the SANAD AI backend on this PC (Windows). Works from any folder.
$ErrorActionPreference = "Stop"
Set-Location -Path $PSScriptRoot

# find Python (python or the "py" launcher)
$py = $null
foreach ($c in @("python", "py")) { if (Get-Command $c -ErrorAction SilentlyContinue) { $py = $c; break } }
if (-not $py) {
    Write-Host "Python was not found. Install Python 3.12 from https://www.python.org/downloads/ and tick 'Add Python to PATH', then run this again." -ForegroundColor Red
    Read-Host "Press Enter to close"; exit 1
}

if (-not (Test-Path ".venv")) { Write-Host "Creating virtual environment (first run only)..."; & $py -m venv .venv }
$venvPy = Join-Path $PSScriptRoot ".venv\Scripts\python.exe"
Write-Host "Installing / checking packages..."
& $venvPy -m pip install -q --disable-pip-version-check -r requirements.txt

if (-not (Test-Path ".env")) { Copy-Item ".env.example" ".env"; Write-Host "Created .env (mock mode: no API key needed)." }

Write-Host ""
Write-Host "SANAD AI server is starting." -ForegroundColor Green
Write-Host "  Unity on this PC uses:  http://127.0.0.1:8000   (already set in ai_config.json)"
$ip = (Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -notlike "127.*" -and $_.IPAddress -notlike "169.*" } | Select-Object -First 1).IPAddress
if ($ip) { Write-Host "  A Quest headset uses:   http://$($ip):8000" }
Write-Host "  Check in a browser:     http://127.0.0.1:8000/health"
Write-Host "Keep this window open while you play. Close it to stop the server."
Write-Host ""
& $venvPy -m uvicorn app.main:app --host 0.0.0.0 --port 8000
