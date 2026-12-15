#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$ROOT_DIR"

if [[ ! -f "$ROOT_DIR/.env" ]]; then
  echo "Error: .env not found in $ROOT_DIR. Copy .env.example to .env first."
  exit 1
fi

# Load environment variables
set -a
source "$ROOT_DIR/.env"
set +a

# Ensure dotnet and dotnet-ef are on PATH when installed in $HOME/.dotnet
if [[ -d "$HOME/.dotnet" ]]; then
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"
fi

BACKEND_PID=""
FRONTEND_PID=""

cleanup() {
  echo ""
  echo "Stopping ClaimBridge backend and frontend..."
  [[ -n "$FRONTEND_PID" ]] && kill "$FRONTEND_PID" 2>/dev/null || true
  [[ -n "$BACKEND_PID" ]] && kill "$BACKEND_PID" 2>/dev/null || true
  wait 2>/dev/null || true
}
trap cleanup EXIT INT TERM

echo "1/4 Starting SQL Server and MinIO containers..."
docker compose --env-file "$ROOT_DIR/.env" -f "$ROOT_DIR/infrastructure/docker-compose.yml" up -d --wait

echo "2/4 Applying EF Core database migrations..."
dotnet ef database update \
  --project "$ROOT_DIR/backend/src/ClaimBridge.Infrastructure" \
  --startup-project "$ROOT_DIR/backend/src/ClaimBridge.Api"

if [[ ! -d "$ROOT_DIR/frontend/node_modules" ]]; then
  echo "Installing frontend dependencies..."
  npm --prefix "$ROOT_DIR/frontend" install
fi

echo "3/4 Starting backend API (http://localhost:5050)..."
dotnet run --project "$ROOT_DIR/backend/src/ClaimBridge.Api" &
BACKEND_PID=$!

echo "4/4 Starting frontend dev server (http://localhost:5173)..."
npm --prefix "$ROOT_DIR/frontend" run dev &
FRONTEND_PID=$!

echo "Waiting for backend and frontend to become ready..."
for _ in $(seq 1 60); do
  if curl -sf "http://localhost:5050/swagger/index.html" >/dev/null 2>&1 || curl -s -o /dev/null "http://localhost:5050"; then
    if curl -sf "http://localhost:5173/login" >/dev/null 2>&1; then
      break
    fi
  fi
  sleep 1
done

LOGIN_URL="http://localhost:5173/login"
echo ""
echo "ClaimBridge is running!"
echo "  Frontend: $LOGIN_URL"
echo "  Backend:  http://localhost:5050"
echo "  MinIO:    http://localhost:9001"
echo "Press Ctrl+C to stop the backend and frontend."
echo ""

if command -v xdg-open >/dev/null 2>&1; then
  xdg-open "$LOGIN_URL" >/dev/null 2>&1 &
fi

wait "$BACKEND_PID" "$FRONTEND_PID"
