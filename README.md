# ScreenShare — LAN screen sharing over MJPEG

WPF-free C#/.NET 10 HTTP screen-capture server. Captures the screen, encodes to JPEG, and streams it in real time to a browser viewer over `multipart/x-mixed-replace` (no JavaScript required on the viewer side).

> **Note:** In the original specification the target was .NET 8; this codebase targets **.NET 10** because only the .NET 10 SDK was available. Changing `TargetFramework` back to `net8.0-windows` is a one-line edit.

---

## 📺 How it works

```
Screen capture (ScreenCapturer)
        │  CopyFromScreen → JPEG (quality/FPS configurable)
        ▼
FrameHub ──► per-client DropOldest channel (depth 1)
        ▼
MjpegStream ──► HTTP GET /stream  (multipart/x-mixed-replace)
        ▼
Browser <img src="/stream">  (works with JS disabled)
```

- **Server:** `HttpListener` + minimal endpoint map (`Program.cs`)
- **Capture:** `ScreenCapturer` (System.Drawing, `CopyFromScreen` + `JpegEncoder`)
- **Streaming:** `FrameHub` fan-out with per-client depth-1 channels (live video prefers dropping stale frames over latency)
- **Auth:** plaintext HTTP Basic Auth; **password-only** authentication (username is not verified, it becomes the viewer display name)

---

## 🚀 Quick start

```bash
# 1. Build
dotnet build ScreenShare.slnx -c Release

# 2. Run (example)
ScreenShare.exe --port 8080 --password adminpw --viewer-password viewpw

# 3. Open in browser
http://<your-ip>:8080/
```

Login with **any username** + `adminpw` for admin, or any username + `viewpw` for viewer.

---

## 🖥️ CLI options

| Option | Description |
|--------|-------------|
| `--port <n>` | HTTP port (default: 8080) |
| `--password <pw>` | Admin password (required for admin role) |
| `--viewer-password <pw>` | Viewer password (optional; omitting disables viewer role separation) |
| `--fixed-password <pw>` | Requires `--password`; use a single shared password for both roles |
| `--fps <n>` | Target capture FPS (1–60, default: 10) |
| `--quality <n>` | JPEG quality 10–100 (default: 70) |
| `--max-width <n>` | Max capture width for downscaling |
| `--monitor <name>` | Monitor device name |
| `--cursor` | Capture mouse cursor |
| `--max-clients <n>` | Concurrent viewer limit |
| `--no-viewer-role` | Restore single-role (admin-only) behaviour |

**Important:** `--fixed-password` **requires** an explicit `--password`. Otherwise it would silently mean an empty password (open stream) — the program now errors with exit code 1 instead. `--no-auth` is deliberately not offered.

---

## 🔐 Roles & authentication

Two separate passwords enforce role separation:

| Role | Password | Can do |
|------|----------|--------|
| **Admin** | `--password` | Start/stop stream, change settings, view admin panel, see viewer list |
| **Viewer** | `--viewer-password` | View page, stream, status, and single frame; 403 on admin endpoints |

- A shared password would defeat role separation, so `--password` and `--viewer-password` must differ.
- `--no-viewer-role` restores single-role behaviour.
- **Username is not authenticated.** Any username works with the correct password; the typed username becomes the viewer's **display name**.
- Viewer names travel in a **cookie** (`ss-viewer-name`) because `<img src="/stream">` cannot send custom headers. Changing the name reopens the MJPEG session so it re-registers.

### Endpoints

| Endpoint | Method | Admin | Viewer |
|----------|--------|-------|--------|
| `/` | GET | 200 | 200 |
| `/stream` | GET | 200 | 200 |
| `/api/frame.jpg` | GET | 200 | 200 |
| `/api/status` | GET | 200 (full clients list) | 200 (empty `clients` array) |
| `/api/me` | GET | 200 | 200 |
| `/api/viewer/name` | POST | 200 | 200 |
| `/api/start` | POST | 200 | **403** |
| `/api/stop` | POST | 200 | **403** |
| `/api/settings` | POST | 200 | **403** |

Admin panel hides start/stop/settings controls for viewers (verified client-side).

---

## 👤 Viewer display names

1. User enters a username in the browser's Basic Auth dialog.
2. `/api/me` returns that username.
3. On first page load, if the login username differs from the last used one, it is adopted as the display name.
4. The viewer can edit the name in the page field; it is saved via `POST /api/viewer/name` and stored in a cookie.
5. Admin sees the name in the **"Кто смотрит" (Who is watching)** panel along with address, bytes transferred, and duration.

Names are sanitised server-side (max 32 chars, control/markup/quote characters stripped) and rendered via `textContent` — no HTML injection.

Empty name falls back to `Наблюдатель N` (Observer N).

---

## 🧱 Firewall (Windows)

No firewall rule exists for ScreenShare.exe by default, so Windows blocks inbound connections from other LAN devices.

On first start the app prints the exact command to run **once as Administrator**:

```cmd
netsh advfirewall firewall add rule name="ScreenShare" dir=in action=allow localport=8080 program="C:\...\ScreenShare.exe"
```

Until this is done, only `localhost` can connect.

---

## 📊 Startup & port conflict

- The startup banner prints **only after** `app.StartAsync()` succeeds.
- If the port is occupied: clean message + exit code 1, **no banner**, and the first instance keeps running.
- `app.WaitForShutdownAsync()` is used (`RunAsync()` after `StartAsync()` would throw "Server has already started").

---

## ⚡ Performance & quality indicators

Two pairs of metrics are exposed in `/api/status`:

| Field | Meaning |
|-------|---------|
| `averageFps` / `averageFrameBytes` | Lifetime averages (since capture started) |
| `recentFps` / `recentFrameBytes` | Exponentially smoothed **current** values |

This matters: changing FPS or quality does **not** instantly move the lifetime average (it dilutes toward history), so the panel shows `recent*` values to reflect the active setting immediately.

FPS is re-read from options on **every capture iteration** (not captured once before the loop), so changing `--fps` at runtime takes effect immediately. JPEG quality is re-read per frame.

---

## ❌ What is NOT implemented

| Feature | Reason |
|---------|--------|
| **WebRTC** | `SIPSorcery` video media track requires native `libh264`, which is not redistributable. Deliberately documented as ❌ in README rather than faked. |
| `--no-auth` | Not offered; auth is mandatory. |
| Shared/fixed password without explicit `--password` | Now errors with exit 1 instead of silently opening the stream. |

Basic Auth is **plaintext HTTP** — documented as unsuitable for untrusted networks.

---

## 📁 File structure

```
ScreenShare/
├── ScreenShare.slnx
├── README.md
├── .gitignore
├── ScreenShare.Core/
│   ├── Capture/
│   │   ├── ScreenCapturer.cs      ← capture loop, FPS/quality re-read per frame
│   │   ├── CaptureOptions.cs
│   │   ├── CaptureStatistics.cs   ← lifetime + recent (smoothed) metrics
│   │   └── Frame.cs
│   ├── Encoding/
│   │   └── JpegEncoder.cs
│   └── Streaming/
│       └── FrameHub.cs            ← DropOldest per-client fan-out
├── ScreenShare.Server/
│   ├── Program.cs                 ← endpoints, AdminOnly policy, startup banner
│   ├── ServerOptions.cs           ← CLI parsing, BasicAuthHandler, Roles
│   ├── BroadcastService.cs        ← capture service, client registry, ApplyOptions
│   ├── ViewerPage.cs              ← viewer HTML/JS, login, name save
│   ├── ViewerNames.cs             ← sanitise, cookie read/write
│   ├── MjpegStream.cs             ← multipart/x-mixed-replace writer
│   ├── StartupBanner.cs           ← firewall detection, allow-command, banner
│   └── Networking/
│       └── NetworkInfo.cs
└── ...
```

---

## 🧪 Verified behaviour (during development)

- FPS change 10 → 30 → 3: actual rate follows target within ~0.2 fps; `recentFps` tracks reality.
- JPEG quality 70 → 100 → 10: measured frame size 122 KB → 407 KB → 54 KB.
- Stop → Start: fresh `CancellationTokenSource` per start; counters preserved; uptime accumulates.
- Viewer/admin role separation: viewer gets 403 on admin endpoints, admin UI hides controls.
- Cyrillic names byte-exact (`Д0-90-Д0-Б0...` = "Анна"); sanitisation verified.

---

## 📜 License

MIT — see `LICENSE`.

---

## ⚠️ Notes for deployment

1. **Install Git for Windows** to push this repo (Git is not installed on the build machine).
2. **Run the `netsh` firewall rule once as Administrator** before other LAN devices can connect.
3. ScreenShare runs **without admin**; NetGuard (separate repo) requires admin.
4. Basic Auth sends credentials in plaintext — do not expose this server to untrusted networks without a tunnel/VPN.
