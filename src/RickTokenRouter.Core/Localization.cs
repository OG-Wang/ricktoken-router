using System.Globalization;

namespace RickTokenRouter.Core;

public enum AppLanguage
{
    Chinese,
    English
}

/// <summary>Shared display translations. Domain values and API contracts remain language-neutral.</summary>
public static class Localization
{
    private static readonly IReadOnlyDictionary<string, (string Chinese, string English)> Texts =
        new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            ["theme"] = ("主题", "Theme"),
            ["language"] = ("语言", "Language"),
            ["chinese"] = ("中文", "Chinese"),
            ["english"] = ("English", "English"),
            ["connection"] = ("连接与认证", "Connection and authentication"),
            ["site"] = ("站点", "Site"),
            ["email"] = ("邮箱", "Email"),
            ["password"] = ("密码", "Password"),
            ["token"] = ("Token", "Token"),
            ["cookie"] = ("Cookie", "Cookie"),
            ["password_keep"] = ("保持不变", "Leave unchanged"),
            ["clear_password"] = ("清除已保存的密码", "Clear saved password"),
            ["clear_token"] = ("清除已保存的 Token", "Clear saved token"),
            ["visit_site"] = ("访问站点", "Open site"),
            ["polling_interval"] = ("轮询间隔", "Polling interval"),
            ["seconds"] = ("秒", "sec"),
            ["secure_auth"] = ("安全保存认证", "Securely save authentication"),
            ["routing_strategy"] = ("路由策略", "Routing strategy"),
            ["platform"] = ("平台", "Platform"),
            ["economy"] = ("省钱", "Economy"),
            ["balanced"] = ("均衡", "Balanced"),
            ["speed"] = ("极速", "Speed"),
            ["group_stickiness"] = ("分组粘性", "Group stickiness"),
            ["price_range"] = ("价格范围", "Price range"),
            ["to"] = ("至", "to"),
            ["confidence_advanced"] = ("置信度高级设置", "Advanced confidence settings"),
            ["confidence_impact"] = ("影响强度", "Impact"),
            ["minimum_confidence"] = ("最低置信度", "Minimum confidence"),
            ["range_0_2"] = ("范围 0-2", "Range: 0-2"),
            ["range_0_1"] = ("范围 0-1", "Range: 0-1"),
            ["save"] = ("保存", "Save"),
            ["refresh"] = ("刷新", "Refresh"),
            ["simulate"] = ("模拟", "Simulate"),
            ["route_now"] = ("立即路由", "Route now"),
            ["manual_select"] = ("手动选择", "Manual selection"),
            ["auto_route"] = ("自动路由", "Automatic routing"),
            ["blacklisted_groups"] = ("黑名单分组", "Blacklisted groups"),
            ["disable"] = ("禁用", "Disable"),
            ["id"] = ("ID", "ID"),
            ["name"] = ("名称", "Name"),
            ["status"] = ("状态", "Status"),
            ["refresh_groups"] = ("刷新后显示分组", "Groups appear after refresh"),
            ["plan_status"] = ("方案状态", "Plan status"),
            ["unknown"] = ("未知", "Unknown"),
            ["group"] = ("分组", "Group"),
            ["plan"] = ("方案", "Plan"),
            ["multiplier"] = ("倍率", "Multiplier"),
            ["first_token"] = ("首字", "First token"),
            ["confidence_samples"] = ("置信度 / 样本", "Confidence / samples"),
            ["weighted_score"] = ("加权得分", "Weighted score"),
            ["last_sample"] = ("最后样本", "Last sample"),
            ["refresh_plans"] = ("刷新后显示方案", "Plans appear after refresh"),
            ["route"] = ("路由", "Route"),
            ["key"] = ("Key", "Key"),
            ["group_name"] = ("分组名称", "Group name"),
            ["refresh_keys"] = ("刷新后显示 Key", "Keys appear after refresh"),
            ["ready"] = ("就绪", "Ready"),
            ["processing"] = ("正在处理", "Processing"),
            ["target_group"] = ("目标分组", "Target group"),
            ["unbound"] = ("未绑定", "Unbound"),
            ["recommended"] = ("推荐", "Recommended"),
            ["available"] = ("可用", "Available"),
            ["warning"] = ("警告", "Warning"),
            ["error"] = ("异常", "Error"),
            ["disabled"] = ("停用", "Disabled"),
            ["blacklisted"] = ("黑名单", "Blacklisted"),
            ["cancel"] = ("取消", "Cancel"),
            ["minimize_to_tray"] = ("最小化到托盘", "Minimize to tray"),
            ["exit"] = ("退出应用", "Exit application"),
            ["close_title"] = ("关闭 RickToken Router", "Close RickToken Router"),
            ["close_question"] = ("关闭 RickToken Router？", "Close RickToken Router?"),
            ["close_description"] = ("选择在系统托盘继续运行，或结束当前进程。", "Choose whether to keep running in the system tray or exit the process."),
            ["open_main_window"] = ("打开主窗口", "Open main window"),
            ["logout"] = ("退出登录", "Log out"),
            ["show_hide_password"] = ("显示或隐藏口令", "Show or hide password"),
            ["login"] = ("登录", "Log in"),
            ["api_only"] = ("API-only", "API-only"),
            ["cookie_tip"] = ("站点开启 Cloudflare 验证时：在浏览器完成验证后复制 Cookie（需包含 cf_clearance）粘贴到这里", "When Cloudflare verification blocks the site, complete it in a browser and paste the Cookie here. It must include cf_clearance."),
            ["platform_tip"] = ("两个平台各存一套路由设置。切换平台会同时切换下面的偏好、价格范围与置信度，并重新载入该平台的分组和令牌", "Each platform has independent routing settings. Switching platforms also switches their preferences, price range, confidence, groups, and keys."),
            ["disabled_restore"] = ("已禁用，点击恢复候选", "Disabled; click to restore candidate"),
            ["disable_group"] = ("点击禁用此分组", "Click to blacklist this group")
        };

    public static string Get(string key, AppLanguage language) =>
        Texts.TryGetValue(key, out var value)
            ? language == AppLanguage.English ? value.English : value.Chinese
            : key;

    public static string Platform(string platform) => platform.Equals("openai", StringComparison.OrdinalIgnoreCase)
        ? "OpenAI"
        : platform.Equals("anthropic", StringComparison.OrdinalIgnoreCase) ? "Anthropic" : platform;

    public static string TranslateMessage(string? message, AppLanguage language)
    {
        if (string.IsNullOrWhiteSpace(message) || language == AppLanguage.Chinese)
        {
            return message ?? string.Empty;
        }

        var exact = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["就绪"] = "Ready", ["配置已保存。"] = "Settings saved.", ["网络连接失败。"] = "Network connection failed.",
            ["请求超时。"] = "Request timed out.", ["操作失败。"] = "Operation failed.", ["未知"] = "Unknown",
            ["没有可用候选"] = "No available candidates", ["已选择初始路由"] = "Initial route selected",
            ["当前路由不可用"] = "Current route is unavailable", ["当前路由已是最优"] = "Current route is already optimal",
            ["新候选优势不足，保持当前路由"] = "The new candidate is not better enough; keeping the current route",
            ["发现更低价格"] = "A lower price was found", ["发现更优速度与价格组合"] = "A better speed/price trade-off was found",
            ["未绑定"] = "Unbound", ["推荐"] = "Recommended", ["可用"] = "Available", ["警告"] = "Warning",
            ["异常"] = "Error", ["停用"] = "Disabled", ["黑名单"] = "Blacklisted", ["手动"] = "Manual",
            ["认证请求头不能包含换行符。"] = "The authentication header cannot contain line breaks.",
            ["当前账号需要验证码或两步验证，请先在 RickToken 网页完成登录验证。"] = "This account requires a CAPTCHA or two-factor authentication. Complete the login verification on the RickToken website first.",
            ["认证配置格式无效。"] = "The authentication configuration is invalid.",
            ["自动登录需要完整的邮箱和密码。"] = "Automatic login requires both an email and a password.",
            ["缺少认证信息。请通过 stdin、环境变量或安全凭据存储提供。"] = "Authentication information is missing. Provide it through stdin, environment variables, or secure credential storage.",
            ["没有选中的 active API Key。请先配置 SelectedKeyIds，或在首次运行时保留一个 active Key。"] = "No active API key is selected. Configure SelectedKeyIds or leave an active key selected on the first run.",
            ["没有选中的 active API Key。请先选择至少一个可用 Key。"] = "No active API key is selected. Select at least one available key.",
            ["所选分组已加入黑名单。"] = "The selected group is blacklisted.",
            ["所选方案不可用，或当前账号没有该分组权限。"] = "The selected plan is unavailable or this account does not have permission for the group.",
            ["服务器返回了空响应。"] = "The server returned an empty response.",
            ["服务器响应缺少 data 字段。"] = "The server response is missing the data field.",
            ["无法读取服务器响应。"] = "The server response could not be read.",
            ["请求过于频繁，请稍后重试。"] = "Too many requests. Try again later.",
            ["认证失败，请检查登录 Token、Cookie 和浏览器 User-Agent。"] = "Authentication failed. Check the login token, cookie, and browser User-Agent.",
            ["当前账号没有执行该操作的权限。"] = "This account does not have permission to perform the operation.",
            ["登录邮箱和密码不能为空。"] = "The login email and password cannot be empty.",
            ["Refresh token 不能为空。"] = "The refresh token cannot be empty.",
            ["认证响应缺少 access token。"] = "The authentication response is missing an access token.",
            ["路由平台不能为空。"] = "The routing platform cannot be empty.",
            ["平台不能为空。"] = "The platform cannot be empty.",
            ["样本数必须大于 0。"] = "The sample count must be greater than 0.",
            ["最大倍率必须是非负有限数值。"] = "The maximum multiplier must be a finite non-negative number.",
            ["实时用量响应缺少 items 数组。"] = "The live usage response is missing the items array.",
            ["供应商大厅响应缺少 items 数组。"] = "The provider hall response is missing the items array.",
            ["请求来源校验失败。"] = "Request origin validation failed.",
            ["访问口令错误。"] = "Incorrect access password.",
            ["登录已失效。"] = "Your session has expired."
        };
        if (exact.TryGetValue(message, out var translated)) return translated;
        if (message == "已停止。") return "Stopped.";
        if (message.StartsWith("未知命令：", StringComparison.Ordinal)) return "Unknown command: " + message[5..];
        if (message.StartsWith("未知 auth 子命令：", StringComparison.Ordinal)) return "Unknown auth subcommand: " + message[10..];
        if (message.StartsWith("auth 需要", StringComparison.Ordinal)) return "auth requires the login or import-token subcommand.";
        if (message.StartsWith("login 需要", StringComparison.Ordinal)) return "login requires --email and --password-stdin.";
        if (message.StartsWith("import-token 需要", StringComparison.Ordinal)) return "import-token requires --stdin.";
        if (message.StartsWith("config 仅支持", StringComparison.Ordinal)) return "config supports only show or set.";
        if (message.StartsWith("--mode 必须是", StringComparison.Ordinal)) return "--mode must be economy, balanced, or speed.";
        if (message.StartsWith("--group-stickiness 必须是", StringComparison.Ordinal)) return "--group-stickiness must be a finite non-negative number.";
        if (message.StartsWith("--selected-keys 必须是", StringComparison.Ordinal)) return "--selected-keys must be a comma-separated list of positive integers.";
        if (message.StartsWith("--blacklisted-groups 必须是", StringComparison.Ordinal)) return "--blacklisted-groups must be a comma-separated list of positive integers.";
        if (message.StartsWith("价格范围必须是", StringComparison.Ordinal)) return "The price range must be finite and non-negative, and the minimum cannot exceed the maximum.";
        if (message.StartsWith("置信度影响强度必须在", StringComparison.Ordinal)) return "Confidence impact must be between 0 and 2.";
        if (message.StartsWith("最低置信度必须在", StringComparison.Ordinal)) return "Minimum confidence must be between 0 and 1.";
        if (message.StartsWith("站点地址必须是有效的", StringComparison.Ordinal)) return "The site URL must be a valid HTTP or HTTPS URL.";
        if (message.StartsWith("站点地址必须使用 HTTPS", StringComparison.Ordinal)) return "The site URL must use HTTPS; loopback HTTP is allowed only when explicitly enabled for development.";
        if (message.StartsWith("所选分组不在允许价格范围", StringComparison.Ordinal)) return "The selected group is outside the allowed price range or its multiplier cannot currently be confirmed.";
        if (message.EndsWith("缺少值。", StringComparison.Ordinal)) return message[..^4] + " is missing a value.";
        if (message.EndsWith("必须是整数。", StringComparison.Ordinal)) return message[..^6] + " must be an integer.";
        if (message.EndsWith("必须是数值。", StringComparison.Ordinal)) return message[..^6] + " must be a number.";
        if (message.StartsWith("另一个 RickTokenRouter 实例", StringComparison.Ordinal)) return "Another RickTokenRouter instance is using the current profile.";
        if (message.StartsWith("配置目录不可写", StringComparison.Ordinal)) return "The configuration directory is not writable. Set a writable HOME or XDG_CONFIG_HOME.";
        if (message.StartsWith("读取或写入本地配置失败", StringComparison.Ordinal)) return "Failed to read or write local configuration.";
        if (message.StartsWith("stdin 中没有有效的凭据", StringComparison.Ordinal)) return "stdin does not contain valid credentials.";
        if (message.StartsWith("Token 有效", StringComparison.Ordinal)) return message.Contains("已安全保存", StringComparison.Ordinal) ? "Token is valid and was saved securely." : "Token is valid but was not saved.";
        if (message.StartsWith("配置已热重载", StringComparison.Ordinal)) return message.Replace("配置已热重载，轮询间隔：", "Configuration reloaded; polling interval: ", StringComparison.Ordinal).Replace(" 秒。", " sec.", StringComparison.Ordinal);
        if (message.StartsWith("配置热重载失败", StringComparison.Ordinal)) return message.Replace("配置热重载失败，继续使用当前配置：", "Configuration reload failed; continuing with current settings: ", StringComparison.Ordinal);
        if (message.StartsWith("审计日志写入失败：", StringComparison.Ordinal)) return "Audit log write failed: " + message[9..];
        if (message.StartsWith("站点地址无效", StringComparison.Ordinal)) return "The site URL is invalid; only HTTP and HTTPS are supported.";
        if (message.StartsWith("已在默认浏览器中打开站点", StringComparison.Ordinal)) return "The site was opened in the default browser.";
        if (message.StartsWith("自动路由已停止", StringComparison.Ordinal)) return "Automatic routing stopped.";
        if (message.StartsWith("自动路由已启动", StringComparison.Ordinal)) return "Automatic routing started.";
        if (message.StartsWith("手动路由监控正常；分组 ", StringComparison.Ordinal)) return message.Replace("手动路由监控正常；分组 ", "Manual routing is healthy; group ", StringComparison.Ordinal).Replace(" 可用。", " is available.", StringComparison.Ordinal);
        if (message.StartsWith("手动分组状态异常或已不再生效", StringComparison.Ordinal)) return "The manually selected group is unavailable or no longer active; automatic routing has been enabled.";
        if (message.Contains("没有绑定分组的 Key，仅展示候选", StringComparison.Ordinal)) return message.Replace("下没有绑定分组的 Key，仅展示候选。", " has no keys bound to a group; showing candidates only.", StringComparison.Ordinal);
        if (message.Contains("没有勾选任何 Key，仅展示候选", StringComparison.Ordinal)) return message.Replace("下没有勾选任何 Key，仅展示候选。", " has no selected keys; showing candidates only.", StringComparison.Ordinal);
        if (message.StartsWith("手动路由未完全生效；", StringComparison.Ordinal)) return message.Replace("手动路由未完全生效；", "Manual routing did not fully apply; ", StringComparison.Ordinal).Replace("切换 ", "switched ", StringComparison.Ordinal).Replace(" 个，失败 ", ", failed ", StringComparison.Ordinal).Replace(" 个。已启用自动路由。", ". Automatic routing enabled.", StringComparison.Ordinal);
        if (message.StartsWith("手动路由完成；", StringComparison.Ordinal)) return message.Replace("手动路由完成；", "Manual routing completed; ", StringComparison.Ordinal).Replace("切换 ", "switched ", StringComparison.Ordinal).Replace(" 个，失败 ", ", failed ", StringComparison.Ordinal).Replace(" 个。自动路由已关闭。", ". Automatic routing disabled.", StringComparison.Ordinal);
        if (message.Contains("；切换 ", StringComparison.Ordinal)) return TranslateMessage(message[..message.IndexOf('；')], language) + message[message.IndexOf('；')..].Replace("；切换 ", "; switched ", StringComparison.Ordinal).Replace(" 个，失败 ", ", failed ", StringComparison.Ordinal).Replace(" 个。", ".", StringComparison.Ordinal);
        if (message.StartsWith("目标分组：无可用候选", StringComparison.Ordinal))
            return "Target group: no available candidate";
        if (message.StartsWith("目标分组：", StringComparison.Ordinal))
            return "Target group:" + message[5..];
        if (message.StartsWith("更新于 ", StringComparison.Ordinal))
            return "Updated " + message[4..];
        return message;
    }

    public static string FormatCount(int count, string noun, AppLanguage language) =>
        language == AppLanguage.English ? $"{count} {noun}{(count == 1 ? "" : "s")}" : $"{count} 个{noun}";
}
