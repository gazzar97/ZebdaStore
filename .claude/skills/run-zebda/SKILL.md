---
name: run-zebda
description: Start the Zebda stack and launch the customer Flutter app on the owner's connected Android phone (USB or wireless debugging), bringing up whatever it needs first (Docker backend: Postgres, API, Admin, Web; adb reverse). Use ONLY when the owner asks to run / start / launch the app or the backend in this project ("run the app", "run zebda", "start everything", "/run-zebda").
---

# Run Zebda (backend + app on the phone)

Reference: repository `README.md` → "Start here" (Steps 3–7). Commands below are for the Bash tool (Git Bash) from the repo root unless noted; the long-running `flutter run` goes in a Terminal panel tab so the owner can hot-reload.

Keep the owner posted in one short line per stage (backend, device, launch). Keep a task list (`update_plan`) for the stages.

## 1. Backend (Docker)

1. Docker must be running: `docker info >/dev/null 2>&1`. If not, tell the owner to start Docker Desktop and stop.
2. `deploy/.env` must exist. If missing, stop and point the owner to README Step 2 (it holds passwords — never create or fill it yourself).
3. Check state:
   ```bash
   docker compose -f deploy/docker-compose.yml ps --format '{{.Service}} {{.State}} {{.CreatedAt}}'
   curl -s -m 5 http://localhost:5080/api/v1/ping
   ```
4. Decide:
   - **Not running / ping fails** → `docker compose -f deploy/docker-compose.yml up --build -d` (run in background if it may exceed 2 min), then poll the ping until it answers (max ~3 min; on failure show `docker compose -f deploy/docker-compose.yml logs --tail 50 api`).
   - **Running, but backend code is newer than the API container** → rebuild with the same `up --build -d`. Check with:
     ```bash
     started=$(docker inspect -f '{{.State.StartedAt}}' zebda-api-1)
     git log -1 --format=%cI -- src deploy   # last committed backend change
     git status --porcelain -- src deploy     # uncommitted backend changes
     ```
     If there are uncommitted/newer changes, rebuild — but first tell the owner in one line that a rebuild restarts the API and signs the app out (unless `JWT_SIGNING_KEY_PEM`/`OTP_PEPPER` are set in `deploy/.env`). If the owner said "don't rebuild", skip.
   - **Running and up to date** → leave it.
5. Never run `down -v` (deletes the database) unless the owner explicitly asks.

URLs to mention when useful: API http://localhost:5080/scalar, Admin http://localhost:5081/login, Web http://localhost:5082, Hangfire http://localhost:5080/hangfire.

## 2. Phone

1. `adb devices -l` and `flutter devices`.
2. Pick the phone (`device` state, not `unauthorized`/`offline`). A wireless phone often shows twice (`<ip>:<port>` and `adb-<serial>-…._adb-tls-connect._tcp`) — same phone; prefer the `<ip>:<port>` serial and always pass `-s <serial>` / `-d <serial>`.
3. No phone listed → ask the owner for the IP:port shown on the phone's *Wireless debugging* screen and run `adb connect <ip>:<port>` (never the pairing port). `unauthorized` → ask them to unlock the phone and accept the prompt. Don't fall back to an emulator or Windows unless the owner asks.
4. Forward the API port (needed after every reconnect):
   ```bash
   adb -s <serial> reverse tcp:5080 tcp:5080 && adb -s <serial> reverse --list
   ```

## 3. Launch the app

1. If an earlier `flutter run` tab from this session is still running, stop it first (`stop_terminal_tab`) — or, if the owner just wants changes applied, send `r`/`R` instead of relaunching.
2. If `mobile/zebda_app/pubspec.yaml` changed since the last run, run `flutter pub get` there first.
3. Start it in a Terminal panel tab (`run_in_terminal`, cwd `<repo>\mobile\zebda_app`, title `flutter run phone`):
   ```
   flutter run -d <serial> --flavor dev -t lib/main_dev.dart --dart-define=API_BASE_URL=http://localhost:5080
   ```
4. Follow it with `read_terminal` (long waits; install over wireless can take 2–3 min) until `Flutter run key commands` / `Dart VM Service` appears. On a build error, show the relevant lines and stop.
   - Exception: if Gradle fails with `Unable to establish loopback connection` (JDK 25 on Windows), create `C:\tmp\uds`, set `$env:JAVA_TOOL_OPTIONS="-Djdk.net.unixdomain.tmpdir=C:\tmp\uds"` in that tab and relaunch once (README → Troubleshooting).

## 4. Report

Tell the owner, briefly:
- app running on <phone>, link the terminal tab; `r` hot reload, `R` restart, `q` quit;
- backend state (left as is / started / rebuilt);
- OTP for sign-in is in the API log, not SMS:
  ```powershell
  docker compose -f deploy/docker-compose.yml logs api | Select-String "console provider"
  ```
- if the phone reconnects, rerun `adb -s <serial> reverse tcp:5080 tcp:5080`.

Don't commit anything, and don't stop the backend at the end — the owner stops it when they want (`docker compose -f deploy/docker-compose.yml down`).
