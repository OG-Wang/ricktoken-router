# RickTokenRouter

An automatic group router for [RickToken](https://ricktoken.top). It reads each group's billing multiplier and measured time to first token, then automatically moves API keys to the group that best matches your cost, balance, or speed preference.

The desktop app, Web console, and CLI share the same routing core.

> [中文版 README](README.zh-CN.md)

## Where the data comes from

Each evaluation reads two endpoints from the site and joins the results by group:

| Endpoint | Provides |
| --- | --- |
| `/api/v1/provider-hall/monitors?range=24h` | Active probe records for each group: time-to-first-token and timestamp for every probe |
| `/api/v1/groups/available` | The actual multiplier for your account on each group |

The provider hall intentionally does not return multipliers because they are account-specific. Joining both responses by `group_id` provides the complete picture.

Latency is the average of **all probe points with a measured first-token latency** in the 24-hour window. Failed probes have no latency data, so they are excluded from the average and do not refresh the "last sample time." A group with a persistent failure will naturally become stale and be removed from contention instead of continuing to compete with an attractive pre-failure average.

## Evidence-based routing

Each round first removes candidates that are not eligible: groups without valid samples, groups whose latest sample has expired, groups below the confidence threshold, platform-mismatched groups, groups for which the account has no permission, blacklisted groups, and groups outside the allowed multiplier range.

**Confidence** is determined by two factors: how recent the latest sample is and how many valid samples exist. Freshness uses continuous decay, with a half-life equal to half of the maximum sample age. The default maximum sample age is 45 minutes and the minimum confidence is `0.40`.

Low confidence does not immediately eliminate a group. Instead, its latency is conservatively adjusted:

```text
conservative latency = measured latency × (1 + confidence impact × (1 - confidence))
```

The confidence impact defaults to `1.0` and ranges from `0` to `2`. Setting it to `0` fully trusts measured values. Increasing it makes groups with less reliable measurements appear slower during comparison.

The remaining candidates are evaluated using the same price/speed model:

```text
price premium = (candidate multiplier - minimum multiplier) / minimum multiplier
speed benefit = baseline candidate conservative latency / candidate conservative latency - 1
weighted score = speed weight × speed benefit - price weight × price premium
```

| Mode | Price weight | Speed weight | Best for |
| --- | ---: | ---: | --- |
| `Economy` | 90% | 10% | Prioritizing cost control |
| `Balanced` | 50% | 50% | Giving price and response speed equal weight |
| `Speed` | 10% | 90% | Prioritizing response speed |

Economy mode does not mean the cheapest group is always selected. A high price weight only makes a higher price harder to justify; if the cheaper group is more than ten times slower, Economy mode can still switch away from it.

When the current group is still valid, a new candidate must also exceed the **group stickiness** threshold (default `0.10`) before a switch is performed. This prevents two similarly ranked groups from oscillating every round.

The multiplier range is a hard constraint. By default, only `0.00x` through `1.50x` is allowed. Groups outside the range are excluded from the candidate pool and cannot be selected manually.

## Two platforms

The Web console separates **OpenAI** and **Anthropic** with tabs. Switching tabs is purely client-side: it does not restart the application or send a request. The desktop app switches platforms with radio buttons in the upper-right corner of the routing strategy view and displays one platform at a time.

Each platform has its own complete set of routing parameters—preference, stickiness, multiplier range, and confidence threshold are independent. This is necessary because the multiplier ranges of the two platforms generally do not overlap, so one shared price ceiling would not be meaningful.

**Keys are strictly isolated by platform.** A key's platform is determined by the group it currently belongs to. OpenAI routing never touches Anthropic keys, and vice versa. A key that is not associated with a group cannot be assigned to a platform, so it is not displayed or routed under either platform.

The Web console's **Simulate**, **Route now**, and automatic routing actions can operate on both platforms at the same time. To leave a platform unchanged, do not select its keys. The desktop app and CLI operate only on the currently selected platform.

## Get started in four steps

### Language selection

Chinese remains available alongside English. In the Web console, use the **Language** selector in the top bar and click **Save** to store the choice in the profile. In the desktop app, use the **Language** selector in the top-right corner; the choice is saved automatically. For the CLI, pass `--language en-US` or set `RICKTOKEN_LANGUAGE=en-US`. Chinese is the default when no language is selected.

### 1. Download

Download the archive matching your operating system and architecture from [Releases](https://github.com/OG-Wang/ricktoken-router/releases):

| System | x64 | ARM64 |
| --- | --- | --- |
| Windows | `RickTokenRouter-win-x64.zip` | `RickTokenRouter-win-arm64.zip` |
| Linux | `RickTokenRouter-linux-x64.zip` | `RickTokenRouter-linux-arm64.zip` |
| macOS | `RickTokenRouter-osx-x64.zip` | `RickTokenRouter-osx-arm64.zip` |

After extraction, there are three directories: `web` (browser-based console), `desktop` (desktop app), and `cli` (command line). Use any one of them; all three share the same configuration.

### 2. Set an access password and start the Web console

The Web console has a login gate to prevent other programs or users on the same machine from directly operating on your keys. The password **must be provided through the `RICKTOKEN_WEB_PASSWORD` environment variable and must be at least 12 characters long**. The application refuses to start without it.

This password is unrelated to your RickToken account password. It is a local password that you create for this application.

**Windows (PowerShell)**

```powershell
# Run this line first; press Enter and then type the password
$env:RICKTOKEN_WEB_PASSWORD = Read-Host 'Set access password (at least 12 characters)'

# Run this line after entering the password
.\web\ricktoken-router-web.exe
```

> ⚠️ **Run the two lines separately.** If you paste the entire block into PowerShell at once, `Read-Host` treats `.\web\ricktoken-router-web.exe` as part of the password and the application will not receive the intended password.

**Windows (CMD)**

```cmd
set /p RICKTOKEN_WEB_PASSWORD=Set access password (at least 12 characters):
web\ricktoken-router-web.exe
```

**Linux / macOS**

```bash
read -rsp 'Set access password (at least 12 characters): ' RICKTOKEN_WEB_PASSWORD && echo
export RICKTOKEN_WEB_PASSWORD
./web/ricktoken-router-web
```

All of the examples above let you enter the password after pressing Enter instead of putting it directly in the command. This keeps it out of the shell history. You can put the password directly in the assignment if convenient, but it will leave a trace.

> ⚠️ Environment variables apply only to **the current terminal window**, so start the application in that same window.
>
> If you set the variable under System Properties → Environment Variables, terminals that were already open cannot see it. Close them and open a new terminal. This is the most common reason for seeing "I set it, but the application says it is missing."

After startup, the application displays its listening address. The default is <http://127.0.0.1:5080> (localhost only; it is not reachable externally). Open it in a browser and sign in with the password you just set.

To use another port, set `RICKTOKEN_WEB_URLS=http://127.0.0.1:5081`.

### 3. Enter the site address and token

After signing in, open **Connection and authentication**:

Set **Site** to `https://ricktoken.top`.

The **Token** must be obtained from your browser. The site uses human verification, so the application cannot automatically sign in with your email and password. Copy the credentials from a browser where you are already signed in:

1. Sign in to <https://ricktoken.top> in your browser.
2. Press **F12** to open Developer Tools and switch to the **Console** tab.
3. Paste and run:

```js
copy(localStorage.getItem('auth_token')); localStorage.getItem('auth_token')
```

The first part, `copy(...)`, puts the token **exactly as-is into the clipboard**, so you can paste it into the application with `Ctrl+V`. The second part prints it as well, so you can confirm that a value was retrieved.

> ⚠️ **Do not manually copy the value printed in the console.** The printed result includes quotation marks (for example, `"eyJhbGci..."`). Pasting those quotation marks makes the token invalid and the application reports an authentication failure. The copy made by `copy()` does not include them.

**Leave email and password empty.** If both fields are filled, the application prefers password login and ignores the token you entered; password login is blocked by human verification.

To avoid pasting the token again after a restart, enable **Securely save authentication**. The token is encrypted using Windows DPAPI (or an equivalent mechanism on Linux/macOS) and stored on disk bound to the current system account. It cannot be decrypted by another user or machine.

### 4. Review the result before switching

**Start with Simulate.** It calculates without changing anything and shows which keys would be moved to which groups if routing were executed.

After confirming that the recommendations are reasonable, click **Route now** to apply them. Observe one or two rounds before finally enabling **Automatic routing**.

| Button | Action | Changes keys? |
| --- | --- | --- |
| Refresh | Bypasses the cache, fetches current data, and recalculates | No |
| Simulate | Calculates and displays what would happen if executed | No |
| Route now | Moves the selected keys to the recommended groups | Yes |
| Manual selection | Selects groups in the plan table and switches to them | Yes |

Manual selection automatically disables automatic routing. Otherwise, the group you selected would be replaced by automatic routing in the next round.

## CLI

The CLI routes only one platform, determined by `platform` in the configuration. Use the Web console to route both platforms together.

```bash
chmod +x cli/ricktoken-router

# Import a browser token (use the F12 console command above); --persist encrypts and saves it
./cli/ricktoken-router auth import-token --stdin --persist

# Simulate first
./cli/ricktoken-router route --once --dry-run --json

# Execute after confirming the result
./cli/ricktoken-router route --once --json

# Keep routing automatically
./cli/ricktoken-router watch --interval 60 --json
```

`watch` reevaluates at the configured interval. When there is no better candidate, it keeps the current group and avoids meaningless switches.

Full command list:

```text
ricktoken-router auth login --email <email> --password-stdin [--persist]
ricktoken-router auth import-token --stdin [--persist]
ricktoken-router route --once [--dry-run] [--json]
ricktoken-router watch [--interval <seconds>] [--dry-run] [--json]
ricktoken-router status [--json]
ricktoken-router config show
ricktoken-router config set [options]
```

Passwords and tokens are not accepted as ordinary command-line arguments. Provide them through stdin, an encrypted credentials file, or environment variables. Run `ricktoken-router --help` for all options.

To blacklist groups you do not want to use:

```bash
./cli/ricktoken-router config set --blacklisted-groups 12,18
```

> `auth login` (email and password) cannot complete on a site with human verification enabled. Use `auth import-token` instead.

## What you get

- **Less manual judgment:** price, weighted first-token latency, confidence, latest sample time, and permissions are compared consistently.
- **More stable choices:** weighted scoring and the switching threshold work together to suppress oscillation.
- **Clearer results:** JSON, the UI, and audit logs show the target group, price premium, latency improvement, and reason for each switch.
- **Lower operating cost:** the CLI can run independently, and the background process makes only the API requests it needs.

## Clear boundaries

RickTokenRouter only puts keys into the appropriate groups. It does not proxy your model traffic, rewrite model names, modify your local Codex configuration, or replace the browser during login. You continue to use the existing RickToken entry point; the router updates a key's group only when necessary.

## What if the site uses Cloudflare human verification?

**The desktop app and CLI** automatically detect challenge pages and use a local Edge/Chrome instance to pass verification. They first try headless mode and open a browser window if that fails. If you see "Verify you are human," click it once manually. After verification, requests automatically include the browser's cookies and User-Agent.

**The Web console does not automatically pass challenges.** It may run on a server without a graphical interface and therefore cannot open a browser. If the Web console encounters a challenge, manually provide a cookie:

1. Open the site home page in a browser and wait for verification to complete.
2. Open F12 → Network → any request → Request Headers, then copy the complete `Cookie` line. It must include `cf_clearance`.
3. Paste it into the **Cookie** field under **Connection and authentication**, then save.

The CLI can also receive it through an environment variable:

```bash
RICKTOKEN_COOKIE='...' ./cli/ricktoken-router route --once --dry-run
```

> `cf_clearance` expires. The desktop app and CLI automatically pass the challenge again; the Web console requires a manual update, or the site administrator can disable the challenge for the API paths.

<details>
<summary>Run as a background service (Linux systemd)</summary>

Run the CLI as a service:

```bash
sudo ./scripts/install-systemd.sh artifacts/linux-x64/cli/ricktoken-router
sudo systemctl enable --now ricktoken-router.service
sudo systemctl enable --now ricktoken-router-keepalive.timer
```

Run the Web console as a service with HTTPS:

```bash
sudo ./scripts/install-web-systemd.sh artifacts/linux-x64/web/ricktoken-router-web
sudo systemctl status ricktoken-router-web.service
```

The installer generates an independent Web password, a credential-encryption master key, and a self-signed certificate. The service listens on `0.0.0.0:5443`. The first visit requires accepting the self-signed certificate. For production, place a reverse proxy with a trusted certificate in front of it and expose the appropriate port.

External listening must use HTTPS. Only for temporary testing on a trusted internal network may you set both `RICKTOKEN_WEB_URLS=http://0.0.0.0:5080` and `RICKTOKEN_WEB_ALLOW_HTTP=1`.

The service runs under a dedicated system user. Credentials are provided through a protected environment file and encrypted storage. See `deploy/systemd` for complete logging and rotation configuration.

`watch` monitors `settings.json` and `credentials.dat` under the selected profile, so saved configuration changes do not require a service restart. Command-line options such as `--interval` still take precedence over configuration files.

</details>

<details>
<summary>Build from source</summary>

Requires the .NET 10 SDK. NuGet uses the Huawei Cloud mirror by default, with the official source as a fallback:

```bash
dotnet restore RickTokenRouter.slnx --configfile NuGet.Config \
  --source https://mirrors.huaweicloud.com/repository/nuget/v3/index.json \
  -p:NuGetAudit=false -m:1
dotnet build RickTokenRouter.slnx -c Release --no-restore -m:1
dotnet run --project tests/RickTokenRouter.Core.Tests/RickTokenRouter.Core.Tests.csproj \
  -c Release --no-restore
```

Package all six targets (`win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, and `osx-arm64`):

```bash
./scripts/package-release.sh
```

</details>

## Code structure

```text
src/RickTokenRouter.Core/       Routing algorithm, API client, authentication, caching, and storage
src/RickTokenRouter.Cli/        Command-line entry point
src/RickTokenRouter.Desktop/    Avalonia desktop app
src/RickTokenRouter.Web/        ASP.NET Core Web console and background polling
src/RickTokenRouter.Browser/    Playwright human-verification handling
tests/                          Deterministic tests without network access
docs/                           Cross-platform and decision design
```

See [`docs/cross-platform-design.md`](docs/cross-platform-design.md) for filtering rules, score derivation, state machines, and security boundaries.

## Acknowledgements

This project is based on [OnRightPath/AIHubRouter](https://github.com/OnRightPath/AIHubRouter). Its routing algorithm—including weighted scoring, confidence decay, and group stickiness—comes from that project.

This project adapts and extends it for RickToken: the data source is now the provider hall's active probe records; OpenAI and Anthropic have separate tabs and platform-isolated key routing; token authentication takes priority over email/password authentication; and the default parameters are aligned with the probe cadence.

Thanks to the original author.
