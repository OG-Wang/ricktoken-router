# RickTokenRouter

给 [RickToken](https://ricktoken.top) 用的分组自动路由器：读取各分组的计费倍率和实测首 Token 延迟，按你设定的省钱 / 均衡 / 极速偏好，自动把 API Key 切换到当前最划算的分组。

桌面端、Web 控制台和 CLI 共用同一套路由核心。

## 数据从哪来

每轮从站点读两个接口再按分组合并：

| 接口 | 提供 |
| --- | --- |
| `/api/v1/provider-hall/monitors?range=24h` | 各分组的主动探测记录：每次探测的首 Token 延迟和时间戳 |
| `/api/v1/groups/available` | 你这个账号在各分组上的实际倍率 |

供应商大厅按设计不返回倍率（倍率是账号专属的），所以两边按 `group_id` 合并后才是完整画面。

延迟取 24 小时窗口内**所有测到首 Token 的探测点**的平均值。探测失败的点没有延迟数据，因此不参与平均，也不刷新"最后样本时间"——一个持续故障的分组会自然变旧、被淘汰，而不是顶着故障前的漂亮均值继续参与竞争。

## 路由有依据，不靠拍脑袋

每轮先淘汰不合格的候选：没有有效样本、最后样本过期、置信度低于门槛、平台不匹配、账号无权限、被拉黑，或倍率超出允许范围的分组，都不进入竞争。

**置信度**由两件事决定：最后一个样本有多新，以及有效样本量有多少。新鲜度按连续衰减计算，半衰期是「最长样本年龄」的一半。默认最长样本年龄 45 分钟、最低置信度 `0.40`。

低置信度不会直接淘汰，而是被保守修正：

```text
保守延迟 = 实测延迟 × (1 + 置信度影响 × (1 - 置信度))
```

置信度影响默认 `1.0`，范围 `0`~`2`。设成 0 表示完全采信实测值；调高则测不准的分组会被当作更慢来对待，在比较中吃亏。

剩下的候选进同一套价格 / 速度模型：

```text
价格溢价 = (候选倍率 - 最低倍率) / 最低倍率
速度收益 = 基准候选保守延迟 / 候选保守延迟 - 1
加权得分 = 速度权重 × 速度收益 - 价格权重 × 价格溢价
```

| 模式 | 价格权重 | 速度权重 | 适合谁 |
| --- | ---: | ---: | --- |
| `Economy`（省钱） | 90% | 10% | 优先控制成本 |
| `Balanced`（均衡） | 50% | 50% | 价格与响应速度同等权衡 |
| `Speed`（极速） | 10% | 90% | 优先响应速度 |

省钱模式并不等于永远选最便宜的。价格权重高只是让"贵一点"更难被接受——当便宜分组慢十几倍时，省钱模式同样会切走。

当前分组仍然有效时，新候选还必须超出**分组粘性**（默认 `0.10`）才会真的切换。这条门槛用来抑制两个水平相近的分组每轮来回横跳。

价格范围是硬约束，默认允许 `0.00x` 到 `1.50x`。范围外的分组既不进候选池，也不能通过手动切换选中。

## 双平台

Web 控制台用标签页把 **OpenAI** 和 **Anthropic** 分开，切换是纯前端的，不需要重启也不发请求。桌面端在「路由策略」右上角用单选钮切换平台，一次显示一个。

两个平台各自持有一整套路由参数——偏好、粘性、价格范围、置信度门槛互不影响。这是必要的：两个平台的倍率区间通常完全不重叠，共用一个价格上限没有意义。

**Key 按平台严格隔离。** 一个 Key 属于哪个平台，由它当前所在分组决定；按 OpenAI 路由时绝不会碰到 Anthropic 的 Key，反之亦然。没有绑定分组的 Key 推断不出平台，任何一个平台下都不会显示，也不会被路由。

Web 控制台的「模拟」「立即路由」和自动路由同时作用于两个平台，想让某个平台不动就不勾选它的 Key。桌面端和 CLI 只作用于当前选中的那个平台。

## 三步开始

### 语言选择

中文仍然保留，同时新增英文版本。Web 控制台可以使用顶部的**语言**选择器，点击**保存**后将选择写入当前 profile；桌面端使用右上角的**语言**选择器，选择会自动保存；CLI 可以传入 `--language en-US`，或设置 `RICKTOKEN_LANGUAGE=en-US`。未选择语言时默认使用中文。

### 1. 下载

从 [Releases](https://github.com/OG-Wang/ricktoken-router/releases) 下载与你的系统和架构匹配的压缩包：

| 系统 | x64 | ARM64 |
| --- | --- | --- |
| Windows | `RickTokenRouter-win-x64.zip` | `RickTokenRouter-win-arm64.zip` |
| Linux | `RickTokenRouter-linux-x64.zip` | `RickTokenRouter-linux-arm64.zip` |
| macOS | `RickTokenRouter-osx-x64.zip` | `RickTokenRouter-osx-arm64.zip` |

解压后有三个目录：`web`（浏览器控制台）、`desktop`（桌面程序）、`cli`（命令行）。任选其一即可，三者共用同一份配置。

### 2. 设置访问口令并启动 Web 控制台

Web 控制台自带一道登录门，防止同一台机器上的其他程序或用户直接操作你的 Key。这道口令**必须通过环境变量 `RICKTOKEN_WEB_PASSWORD` 设置，且至少 12 个字符**，没设置程序会拒绝启动。

它和你的 RickToken 账号密码没有任何关系，是你自己现编的一个本地口令。

**Windows（PowerShell）**

```powershell
# 先执行这一行，回车后再输入口令
$env:RICKTOKEN_WEB_PASSWORD = Read-Host '设置访问口令（至少 12 位）'

# 输完口令后，再执行这一行
.\web\ricktoken-router-web.exe
```

> ⚠️ **两行要分开执行。** 整段一起粘贴进 PowerShell 的话，`Read-Host` 会把第二行 `.\web\ricktoken-router-web.exe` 当成你输入的口令，程序随后拿不到正确口令。

**Windows（CMD）**

```cmd
set /p RICKTOKEN_WEB_PASSWORD=设置访问口令（至少 12 位）:
web\ricktoken-router-web.exe
```

**Linux / macOS**

```bash
read -rsp '设置访问口令（至少 12 位）: ' RICKTOKEN_WEB_PASSWORD && echo
export RICKTOKEN_WEB_PASSWORD
./web/ricktoken-router-web
```

上面几种写法都是**回车后再输入口令**，而不是直接写在命令里——这样口令不会留在命令历史文件中。你也可以直接把口令写进赋值语句，方便但会留痕。

> ⚠️ 环境变量只对**当前这个终端窗口**有效，必须在同一个窗口里接着启动程序。
>
> 如果你是在「系统属性 → 环境变量」里设置的，那么**已经打开的终端读不到它**，必须关掉重开一个新终端。这是最常见的"我明明设了却说没设"的原因。

启动后会显示监听地址，默认是 <http://127.0.0.1:5080>（只监听本机，外部访问不到）。用浏览器打开，输入刚才设的口令登录。

想换端口就再设一个 `RICKTOKEN_WEB_URLS=http://127.0.0.1:5081`。

### 3. 填入站点地址和 Token

登录后在「连接与认证」区域：

**站点**填 `https://ricktoken.top`。

**Token** 需要从浏览器里取。站点开启了人机验证，程序无法用邮箱密码自动登录，所以要把你浏览器里已登录的凭据复制过来：

1. 用浏览器正常登录 <https://ricktoken.top>
2. 按 **F12** 打开开发者工具，切到 **Console**（控制台）标签
3. 粘贴并回车：

```js
copy(localStorage.getItem('auth_token')); localStorage.getItem('auth_token')
```

前半句 `copy(...)` 把 Token **原样放进剪贴板**，直接到程序里 `Ctrl+V` 即可；后半句把它同时打印出来，方便你确认确实取到了东西。

> ⚠️ **不要从控制台打印出来的内容里手动复制。** 打印结果两端带着引号（`"eyJhbGci..."`），连引号一起粘进去 Token 就是无效的，程序会报「认证失败」。用 `copy()` 放进剪贴板的那份没有引号。

**邮箱和密码留空。** 只要这两栏都填了，程序就会优先尝试密码登录并忽略你填的 Token，而密码登录必然被人机验证拦下。

想让 Token 在重启后不用重贴，勾上**「安全保存认证」**——它用 Windows DPAPI（或 Linux/macOS 上的等价机制）加密后落盘，与当前系统账户绑定，换用户或换机器都解不开。

### 4. 先看结果，再切换

**先点「模拟」。** 它只计算不改动，会告诉你如果真执行会把哪些 Key 换到哪个分组。

确认推荐结果合理后，再点「立即路由」真正执行；观察一两轮没问题，最后才打开「自动路由」撒手。

| 按钮 | 作用 | 会改 Key 吗 |
| --- | --- | --- |
| 刷新 | 绕过缓存重新拉取最新数据并计算 | 否 |
| 模拟 | 计算并展示"如果执行会怎样" | 否 |
| 立即路由 | 把选中的 Key 换到推荐分组 | 是 |
| 手动选择 | 你自己在方案表里指定分组并切过去 | 是 |

手动选择会自动关闭自动路由——否则你手选的分组下一轮就被自动路由换回去了。

## CLI

CLI 只路由单个平台，由配置里的 `platform` 决定；要两个平台一起路由请用 Web 控制台。

```bash
chmod +x cli/ricktoken-router

# 导入浏览器 Token（用上面 F12 控制台那条命令取），--persist 表示加密保存
./cli/ricktoken-router auth import-token --stdin --persist

# 先模拟
./cli/ricktoken-router route --once --dry-run --json

# 确认无误后真正执行
./cli/ricktoken-router route --once --json

# 持续自动路由
./cli/ricktoken-router watch --interval 60 --json
```

`watch` 按间隔重新评估；没有更好的候选时保持当前分组，不制造无意义的切换。

完整命令：

```text
ricktoken-router auth login --email <email> --password-stdin [--persist]
ricktoken-router auth import-token --stdin [--persist]
ricktoken-router route --once [--dry-run] [--json]
ricktoken-router watch [--interval <seconds>] [--dry-run] [--json]
ricktoken-router status [--json]
ricktoken-router config show
ricktoken-router config set [options]
```

密码和 Token 不接受普通命令行参数，只能通过 stdin、加密凭据文件或环境变量提供。运行 `ricktoken-router --help` 查看完整选项。

拉黑不想要的分组：

```bash
./cli/ricktoken-router config set --blacklisted-groups 12,18
```

> `auth login`（邮箱密码）在开启了人机验证的站点上无法完成，请用 `auth import-token`。

## 你会得到什么

- **更少的手工判断**：价格、加权首 Token 延迟、置信度、最后样本时间和权限统一比较
- **更稳定的选择**：加权得分和切换门槛共同抑制抖动
- **更清楚的结果**：JSON、界面和审计日志都能看到目标分组、价格溢价、延迟改善和切换原因
- **更小的运行成本**：CLI 可单独运行，后台只做必要的 API 请求

## 边界很清楚

RickTokenRouter 只负责"把 Key 放到合适的分组"。它不转发你的模型流量，不改写模型名，不修改本地 Codex 配置，也不代替浏览器完成登录。你仍然使用原有的 RickToken 入口，路由器只在需要时更新 Key 的分组。

## 站点开启 Cloudflare 人机验证怎么办

**桌面端和 CLI** 会自动识别挑战页，并调用本机 Edge/Chrome 通过验证（先无头模式，失败后弹出浏览器窗口；出现「确认您是真人 / Verify you are human」时手动点一次）。过盾成功后请求会自动携带浏览器的 Cookie 与 User-Agent。

**Web 控制台不带自动过盾**——它可能运行在没有图形界面的服务器上，弹不出浏览器。如果 Web 控制台遇到挑战，请手动补一个 Cookie：

1. 用浏览器打开站点首页，等待验证通过
2. F12 → Network → 任意请求 → Request Headers，复制整行 `Cookie`（需包含 `cf_clearance`）
3. 粘贴到「连接与认证」的 **Cookie** 字段后保存

CLI 也可以用环境变量提供：

```bash
RICKTOKEN_COOKIE='...' ./cli/ricktoken-router route --once --dry-run
```

> `cf_clearance` 会过期。桌面端和 CLI 会自动重新过盾；Web 控制台需要手动更新，或联系站长对 API 路径关闭挑战。

<details>
<summary>后台常驻（Linux systemd）</summary>

CLI 常驻：

```bash
sudo ./scripts/install-systemd.sh artifacts/linux-x64/cli/ricktoken-router
sudo systemctl enable --now ricktoken-router.service
sudo systemctl enable --now ricktoken-router-keepalive.timer
```

Web 控制台常驻（带 HTTPS）：

```bash
sudo ./scripts/install-web-systemd.sh artifacts/linux-x64/web/ricktoken-router-web
sudo systemctl status ricktoken-router-web.service
```

安装器会生成独立的 Web 口令、凭据加密主密钥和自签名证书，服务监听 `0.0.0.0:5443`。首次访问需要接受自签名证书；生产环境建议在前面挂一个带正式证书的反向代理，并放行相应端口。

外网监听必须使用 HTTPS。仅在可信内网临时测试时，才可以同时设置 `RICKTOKEN_WEB_URLS=http://0.0.0.0:5080` 和 `RICKTOKEN_WEB_ALLOW_HTTP=1`。

服务以独立系统用户运行，凭据通过受保护的环境文件和加密存储提供。完整日志与轮转配置见 `deploy/systemd`。

`watch` 会监视该 profile 下的 `settings.json` 与 `credentials.dat`，配置保存后无需重启服务。命令行参数（例如 `--interval`）仍优先于配置文件。

</details>

<details>
<summary>从源码构建</summary>

需要 .NET 10 SDK。NuGet 默认优先使用华为云镜像，官方源作为兜底：

```bash
dotnet restore RickTokenRouter.slnx --configfile NuGet.Config \
  --source https://mirrors.huaweicloud.com/repository/nuget/v3/index.json \
  -p:NuGetAudit=false -m:1
dotnet build RickTokenRouter.slnx -c Release --no-restore -m:1
dotnet run --project tests/RickTokenRouter.Core.Tests/RickTokenRouter.Core.Tests.csproj \
  -c Release --no-restore
```

打包全部六个目标（`win-x64`、`win-arm64`、`linux-x64`、`linux-arm64`、`osx-x64`、`osx-arm64`）：

```bash
./scripts/package-release.sh
```

</details>

## 代码结构

```text
src/RickTokenRouter.Core/       路由算法、API 客户端、认证、缓存和存储
src/RickTokenRouter.Cli/        命令行入口
src/RickTokenRouter.Desktop/    Avalonia 桌面端
src/RickTokenRouter.Web/        ASP.NET Core Web 控制台与后台轮询
src/RickTokenRouter.Browser/    Playwright 人机验证处理
tests/                          无网络确定性测试
docs/                           跨平台与决策设计
```

过滤条件、评分推导、状态机和安全边界见 [`docs/cross-platform-design.md`](docs/cross-platform-design.md)。

## 致谢

本项目基于 [OnRightPath/AIHubRouter](https://github.com/OnRightPath/AIHubRouter) 开发，路由算法（加权评分、置信度衰减、分组粘性）来自该项目。

在其基础上做了针对 RickToken 的适配和扩展：数据源改为供应商大厅的主动探测记录、OpenAI / Anthropic 双平台标签页与按平台隔离的 Key 路由、Token 优先于邮箱密码的认证顺序，以及一批与探测节奏匹配的默认参数。

感谢原作者。
