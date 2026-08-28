using RickTokenRouter.Core;

namespace RickTokenRouter.Web;

public sealed class WebRouterCoordinator : BackgroundService
{
    /// <summary>
    /// 参与路由的平台。sub2api 还有 gemini / grok，本客户端暂不纳入。
    /// 顺序决定界面上标签页的顺序。
    /// </summary>
    public static readonly IReadOnlyList<string> RoutedPlatforms = ["openai", "anthropic"];

    private static readonly Dictionary<string, string> PlatformDisplayNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["openai"] = "OpenAI",
        ["anthropic"] = "Anthropic"
    };

    private readonly AppSettingsStore _store = new();
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly object _stateLock = new();
    private readonly Dictionary<string, RoutingService> _services = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PlatformRunState> _platformState = new(StringComparer.OrdinalIgnoreCase);
    private PersistentAppSettings _settings;
    private PersistentCredentials _credentials;
    private ProfileLock? _profileLock;
    private bool _isBusy;
    private string _status = "就绪";
    private string _statusKind = "neutral";
    private DateTimeOffset? _lastUpdatedAt;
    private DateTimeOffset _nextAutoRun = DateTimeOffset.MinValue;

    public WebRouterCoordinator()
    {
        var snapshot = _store.Load();
        _settings = SeedPlatformSettings(ApplyEnvironmentSettings(snapshot.Settings));
        _credentials = ApplyEnvironmentCredentials(snapshot.Credentials ?? new PersistentCredentials());
        foreach (var platform in RoutedPlatforms)
        {
            _platformState[platform] = new PlatformRunState();
        }
    }

    public WebDashboard GetDashboard()
    {
        lock (_stateLock)
        {
            return BuildDashboard();
        }
    }

    public async Task<WebDashboard> SaveSettingsAsync(
        SettingsUpdateRequest request,
        CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken);
        SetBusy(true);
        try
        {
            ValidateSettings(request);
            var oldSettings = _settings;
            var credentials = _credentials with
            {
                Email = request.Email.Trim(),
                Password = request.ClearPassword
                    ? string.Empty
                    : request.Password is null ? _credentials.Password : request.Password,
                BearerToken = request.ClearBearerToken
                    ? string.Empty
                    : request.BearerToken is null ? _credentials.BearerToken :
                        CredentialParser.NormalizeBearerToken(request.BearerToken)
            };

            var platformSettings = new Dictionary<string, PlatformRoutingSettings>(
                _settings.PlatformSettings,
                StringComparer.OrdinalIgnoreCase);
            foreach (var update in request.Platforms)
            {
                if (!IsRoutedPlatform(update.Platform))
                {
                    continue;
                }

                platformSettings[update.Platform] = new PlatformRoutingSettings
                {
                    RoutingMode = update.RoutingMode,
                    GroupStickiness = update.GroupStickiness,
                    MinimumPriceMultiplier = update.MinimumPriceMultiplier,
                    MaximumPriceMultiplier = update.MaximumPriceMultiplier,
                    ConfidenceImpact = update.ConfidenceImpact,
                    MinimumConfidence = update.MinimumConfidence
                };
            }

            var settings = _settings with
            {
                BaseUrl = request.BaseUrl.Trim().TrimEnd('/'),
                PollingIntervalSeconds = Math.Clamp(request.PollingIntervalSeconds, 30, 3600),
                PersistCredentials = request.PersistCredentials,
                ThemeMode = request.ThemeMode,
                Language = request.Language,
                PlatformSettings = platformSettings,
                KeySelectionInitialized = HasAnyResult()
                    ? true
                    : request.SelectedKeyIds.Length > 0 ||
                        (_settings.KeySelectionInitialized && _settings.SelectedKeyIds.Length > 0),
                SelectedKeyIds = request.SelectedKeyIds.Where(id => id > 0).Distinct().Order().ToArray(),
                BlacklistedGroupIds = request.BlacklistedGroupIds.Where(id => id > 0).Distinct().Order().ToArray()
            };

            // 扁平字段跟随主平台，让 CLI / Desktop 读到一份自洽的配置。
            settings = SyncFlatRoutingFields(settings);

            if (settings.PersistCredentials && !_store.CanPersistCredentials)
            {
                throw new InvalidOperationException(_store.CredentialProtection);
            }

            _store.Save(settings, settings.PersistCredentials ? credentials : null);
            lock (_stateLock)
            {
                _settings = settings;
                _credentials = credentials;
                _status = "配置已保存。";
                _statusKind = "success";

                var siteChanged = !string.Equals(
                    oldSettings.BaseUrl,
                    settings.BaseUrl,
                    StringComparison.OrdinalIgnoreCase);
                var blacklistChanged = !oldSettings.BlacklistedGroupIds.SequenceEqual(settings.BlacklistedGroupIds);
                foreach (var platform in RoutedPlatforms)
                {
                    // 阈值变了旧结果就不再成立，清掉以免界面显示过时的推荐。
                    if (siteChanged ||
                        blacklistChanged ||
                        !Equals(
                            oldSettings.PlatformSettings.GetValueOrDefault(platform),
                            settings.PlatformSettings.GetValueOrDefault(platform)))
                    {
                        _platformState[platform] = new PlatformRunState();
                    }
                }

                // 换了站点，之前那套 Key 选择多半在新站点里根本不存在，
                // 留着会让 KeySelectionPolicy 筛出空集合从而卡死。
                if (siteChanged)
                {
                    _settings = _settings with { KeySelectionInitialized = false, SelectedKeyIds = [] };
                    _store.Save(_settings, _settings.PersistCredentials ? credentials : null);
                }
            }

            ResetServices();
            _nextAutoRun = DateTimeOffset.MinValue;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            SetError(exception);
        }
        finally
        {
            SetBusy(false);
            _operationGate.Release();
        }

        return GetDashboard();
    }

    public Task<WebDashboard> RunCycleAsync(
        bool dryRun,
        bool forceRefresh,
        CancellationToken cancellationToken) =>
        RunCycleCoreAsync(dryRun, forceRefresh, cancellationToken);

    public async Task<WebDashboard> RouteManuallyAsync(
        long groupId,
        string platform,
        CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken);
        SetBusy(true);
        try
        {
            if (groupId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(groupId));
            }

            if (!IsRoutedPlatform(platform))
            {
                throw new ArgumentException("未知的平台。", nameof(platform));
            }

            if (_settings.AutoRoutingEnabled)
            {
                var settings = _settings with { AutoRoutingEnabled = false };
                _store.Save(settings, settings.PersistCredentials ? _credentials : null);
                lock (_stateLock)
                {
                    _settings = settings;
                }
            }

            EnsureServices();
            var result = await _services[platform].RouteManuallyAsync(
                groupId,
                forceAccountRefresh: true,
                cancellationToken);
            lock (_stateLock)
            {
                var group = result.TargetGroup;
                var state = _platformState[platform];
                _platformState[platform] = state with
                {
                    LastResult = state.LastResult is { } previous
                        ? previous with
                        {
                            Keys = result.Keys,
                            SelectedKeyIds = result.SelectedKeyIds,
                            KeyResults = result.KeyResults,
                            CompletedAt = result.CompletedAt
                        }
                        : null,
                    Status = state.LastResult is null
                        ? $"已将所选 Key 路由到 {group.Id} / {group.Name}。"
                        : $"手动路由完成；切换 {result.ChangedKeyCount} 个，失败 {result.FailedKeyCount} 个。",
                    StatusKind = result.FailedKeyCount == 0 ? "success" : "error",
                    LastUpdatedAt = result.CompletedAt
                };
                _status = $"{DisplayName(platform)} 手动路由完成；自动路由已关闭。";
                _statusKind = result.FailedKeyCount == 0 ? "success" : "error";
                _lastUpdatedAt = result.CompletedAt;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            SetError(exception);
        }
        finally
        {
            SetBusy(false);
            _operationGate.Release();
        }

        return GetDashboard();
    }

    public async Task<WebDashboard> SetAutoRoutingAsync(bool enabled, CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken);
        SetBusy(true);
        try
        {
            var settings = _settings with { AutoRoutingEnabled = enabled };
            _store.Save(settings, settings.PersistCredentials ? _credentials : null);
            lock (_stateLock)
            {
                _settings = settings;
                _status = enabled ? "自动路由已启动。" : "自动路由已停止。";
                _statusKind = "success";
            }

            _nextAutoRun = enabled ? DateTimeOffset.MinValue : DateTimeOffset.MaxValue;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            SetError(exception);
        }
        finally
        {
            SetBusy(false);
            _operationGate.Release();
        }

        return GetDashboard();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            bool shouldRun;
            int interval;
            lock (_stateLock)
            {
                shouldRun = _settings.AutoRoutingEnabled && DateTimeOffset.UtcNow >= _nextAutoRun;
                interval = _settings.PollingIntervalSeconds;
            }

            if (shouldRun)
            {
                await RunCycleCoreAsync(dryRun: false, forceRefresh: false, stoppingToken);
                _nextAutoRun = DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(interval, 30, 3600));
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken);
        }
    }

    private async Task<WebDashboard> RunCycleCoreAsync(
        bool dryRun,
        bool forceRefresh,
        CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken);
        SetBusy(true);
        try
        {
            PrepareForKeyDiscovery();
            EnsureServices();

            // 顺序跑，不并发：provider-hall 在 sub2api 侧挂着 Heavy 限流器
            // （backend/internal/server/routes/user.go 的 providerHall 分组）。
            var errors = new List<string>();
            foreach (var platform in RoutedPlatforms)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (await RunPlatformAsync(platform, dryRun, forceRefresh, cancellationToken) is { } error)
                {
                    errors.Add($"{DisplayName(platform)}：{error}");
                }
            }

            lock (_stateLock)
            {
                if (errors.Count > 0)
                {
                    _status = string.Join("；", errors);
                    _statusKind = "error";
                }
                else
                {
                    var changed = RoutedPlatforms.Sum(p => _platformState[p].LastResult?.ChangedKeyCount ?? 0);
                    var failed = RoutedPlatforms.Sum(p => _platformState[p].LastResult?.FailedKeyCount ?? 0);
                    _status = dryRun
                        ? $"模拟完成；两个平台共 {changed} 个 Key 可切换。"
                        : $"路由完成；切换 {changed} 个，失败 {failed} 个。";
                    _statusKind = failed == 0 ? "success" : "error";
                }

                _lastUpdatedAt = DateTimeOffset.UtcNow;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            SetError(exception);
        }
        finally
        {
            SetBusy(false);
            _operationGate.Release();
        }

        return GetDashboard();
    }

    /// <summary>跑一个平台，返回错误信息；成功返回 null。单个平台失败不影响另一个。</summary>
    private async Task<string?> RunPlatformAsync(
        string platform,
        bool dryRun,
        bool forceRefresh,
        CancellationToken cancellationToken)
    {
        try
        {
            // allowEmptyKeySelection：只有 openai Key 的用户不该让 anthropic 标签每轮报错。
            // 该平台没有可路由的 Key 时仍然算出候选列表，只是不动任何 Key。
            var result = await _services[platform].RunOnceAsync(
                dryRun,
                forceRefresh,
                cancellationToken,
                selectedKeyIds: null,
                allowEmptyKeySelection: true);
            lock (_stateLock)
            {
                var idle = result.SelectedKeyIds.Count == 0;
                _platformState[platform] = new PlatformRunState
                {
                    LastResult = result,
                    Status = idle
                        ? "该平台没有可路由的 Key，仅展示候选。"
                        : $"{ReasonText(result.Decision.Reason)}；切换 {result.ChangedKeyCount} 个，失败 {result.FailedKeyCount} 个。",
                    StatusKind = idle ? "neutral" : result.FailedKeyCount == 0 ? "success" : "error",
                    LastUpdatedAt = result.CompletedAt
                };
            }

            return null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var message = SafeMessage(exception);
            lock (_stateLock)
            {
                _platformState[platform] = _platformState[platform] with
                {
                    Status = message,
                    StatusKind = "error"
                };
            }

            return message;
        }
    }

    private void PrepareForKeyDiscovery()
    {
        bool resetSelection;
        lock (_stateLock)
        {
            resetSelection = !HasAnyResult() &&
                _settings.KeySelectionInitialized &&
                _settings.SelectedKeyIds.Length == 0;
            if (resetSelection)
            {
                _settings = _settings with { KeySelectionInitialized = false };
            }
        }

        if (resetSelection)
        {
            _store.Save(_settings, _settings.PersistCredentials ? _credentials : null);
            ResetServices();
        }
    }

    private WebDashboard BuildDashboard()
    {
        var settings = _settings;
        var blacklistedIds = settings.BlacklistedGroupIds.ToHashSet();
        var autoSelectedIds = _platformState.Values
            .SelectMany(state => state.LastResult?.SelectedKeyIds ?? [])
            .Distinct()
            .Order()
            .ToArray();
        var effectiveSelectedIds = settings.KeySelectionInitialized || autoSelectedIds.Length == 0
            ? settings.SelectedKeyIds
            : autoSelectedIds;
        var selectedIds = effectiveSelectedIds.ToHashSet();

        var platforms = RoutedPlatforms
            .Select(platform => BuildPlatformView(platform, settings, selectedIds, blacklistedIds))
            .ToArray();

        return new WebDashboard(
            new WebSettings(
                settings.BaseUrl,
                _credentials.Email,
                !string.IsNullOrWhiteSpace(_credentials.Password),
                !string.IsNullOrWhiteSpace(_credentials.BearerToken),
                settings.PollingIntervalSeconds,
                settings.PersistCredentials,
                _store.CanPersistCredentials,
                _store.CredentialProtection,
                settings.ThemeMode,
                settings.Language,
                effectiveSelectedIds,
                settings.BlacklistedGroupIds),
            platforms,
            _isBusy,
            settings.AutoRoutingEnabled,
            _status,
            _statusKind,
            "API-only",
            _lastUpdatedAt);
    }

    private WebPlatformView BuildPlatformView(
        string platform,
        PersistentAppSettings settings,
        IReadOnlySet<long> selectedIds,
        IReadOnlySet<long> blacklistedIds)
    {
        var state = _platformState[platform];
        var result = state.LastResult;
        var groupsById = result?.Groups.GroupBy(group => group.Id)
            .ToDictionary(group => group.Key, group => group.First()) ?? [];
        var targetId = result?.Decision.Target?.Group.Id;

        var groups = (result?.Groups ?? [])
            .Where(group => group.Platform.Equals(platform, StringComparison.OrdinalIgnoreCase))
            .GroupBy(group => group.Id)
            .Select(group => group.First())
            .OrderBy(group => group.Id)
            .Select(group => new WebGroupRow(
                group.Id,
                group.Name,
                group.Platform,
                group.Status,
                blacklistedIds.Contains(group.Id)))
            .ToArray();

        var providers = (result?.Providers ?? [])
            .Where(provider => provider.Platform.Equals(platform, StringComparison.OrdinalIgnoreCase))
            .Select(provider => BuildProviderRow(
                provider,
                groupsById,
                result!.Evaluation,
                targetId,
                blacklistedIds))
            .OrderByDescending(provider => provider.WeightedScore)
            .ThenBy(provider => provider.GroupId)
            .ToArray();

        // Key 也按平台分开，判据和 RoutingService.BelongsToCurrentPlatform 保持一致：
        // 先按 group_id 查分组，查不到再看 Key 自带的 group 对象。
        // 两级都推不出平台的 Key（没绑定分组）两个标签都不显示。
        var keys = (result?.Keys ?? [])
            .Where(key => KeyPlatform(key, groupsById) is { } keyPlatform &&
                keyPlatform.Equals(platform, StringComparison.OrdinalIgnoreCase))
            .Select(key => new WebKeyRow(
                key.Id,
                key.Name,
                key.Status,
                key.GroupId,
                key.Group?.Name ?? "未绑定",
                selectedIds.Contains(key.Id)))
            .ToArray();

        var target = result?.Decision.Target;
        var candidateSummary = target is null
            ? result is null ? "目标分组：-" : "目标分组：无可用候选"
            : $"目标分组：{target.Group.Id} / 方案：{DisplayPlan(target.Provider, target.Group)} / " +
                $"{target.EffectiveMultiplier:0.####}x / {FormatLatency(target.Provider.FirstTokenLatencyMs)}";

        var scoped = settings.ForPlatform(platform);
        return new WebPlatformView(
            platform,
            DisplayName(platform),
            new WebPlatformSettings(
                scoped.RoutingMode,
                scoped.CreatePolicy().MinimumScoreAdvantageToSwitch,
                scoped.MinimumPriceMultiplier,
                scoped.MaximumPriceMultiplier,
                scoped.ConfidenceImpact,
                scoped.MinimumConfidence),
            providers,
            groups,
            keys,
            state.Status,
            state.StatusKind,
            candidateSummary,
            state.LastUpdatedAt);
    }

    private static string? KeyPlatform(ApiKeyInfo key, IReadOnlyDictionary<long, GroupInfo> groupsById) =>
        key.GroupId is { } groupId && groupsById.TryGetValue(groupId, out var group)
            ? group.Platform
            : key.Group?.Platform;

    private static WebProviderRow BuildProviderRow(
        ProviderStatus provider,
        IReadOnlyDictionary<long, GroupInfo> groups,
        RouteEvaluation evaluation,
        long? targetGroupId,
        IReadOnlySet<long> blacklistedGroupIds)
    {
        var candidate = evaluation.EligibleCandidates.FirstOrDefault(item =>
            item.Group.Id == provider.GroupId && item.Provider.Id == provider.Id);
        var multiplier = candidate?.EffectiveMultiplier ?? provider.PriceMultiplier;
        var score = candidate is null ? null : RoutingEngine.CalculateWeightedScore(evaluation, candidate);
        var state = provider.GroupId is { } groupId && blacklistedGroupIds.Contains(groupId)
            ? "黑名单"
            : provider.GroupId == targetGroupId
                ? "推荐"
                : !provider.Enabled ? "停用" : !provider.Available ? "异常" :
                    provider.HasWarnings ? "警告" : "可用";
        var canManualRoute = provider.GroupId is { } manualGroupId &&
            groups.TryGetValue(manualGroupId, out var group) &&
            group.Status.Equals("active", StringComparison.OrdinalIgnoreCase) &&
            !blacklistedGroupIds.Contains(manualGroupId);

        return new WebProviderRow(
            provider.Id,
            provider.GroupId,
            provider.GroupId is { } id && groups.TryGetValue(id, out var info)
                ? DisplayPlan(provider, info)
                : provider.PlanType,
            double.IsFinite(multiplier) ? multiplier : null,
            provider.FirstTokenLatencyMs is >= 0 and var latency && double.IsFinite(latency) ? latency : null,
            provider.LatencyConfidence,
            provider.UsageSampleCount,
            score,
            state,
            provider.CheckedAt,
            canManualRoute,
            provider.GroupId == targetGroupId);
    }

    private void EnsureServices()
    {
        if (_services.Count == RoutedPlatforms.Count)
        {
            return;
        }

        // profile 锁是协调器级别的，多个 RoutingService 实例共用这一把。
        _profileLock ??= ProfileLock.TryAcquire(_store.StorageDirectory)
            ?? throw new InvalidOperationException("另一个 RickTokenRouter 实例正在使用当前 profile。");

        foreach (var platform in RoutedPlatforms)
        {
            if (_services.ContainsKey(platform))
            {
                continue;
            }

            _services[platform] = new RoutingService(
                _settings.ForPlatform(platform),
                _credentials,
                // 每个平台一份路由状态，共用会让分组粘性失效。
                new JsonRouteStateStore(_store.StorageDirectory, platform),
                persistCredentials: (updated, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    PersistentAppSettings currentSettings;
                    lock (_stateLock)
                    {
                        _credentials = updated;
                        currentSettings = _settings;
                    }

                    if (currentSettings.PersistCredentials)
                    {
                        _store.Save(currentSettings, updated);
                    }

                    return Task.CompletedTask;
                });
        }
    }

    private void ResetServices()
    {
        foreach (var service in _services.Values)
        {
            service.Dispose();
        }

        _services.Clear();
        _profileLock?.Dispose();
        _profileLock = null;
    }

    private bool HasAnyResult() => _platformState.Values.Any(state => state.LastResult is not null);

    private static bool IsRoutedPlatform(string? platform) =>
        platform is not null &&
        RoutedPlatforms.Contains(platform, StringComparer.OrdinalIgnoreCase);

    private static string DisplayName(string platform) =>
        PlatformDisplayNames.TryGetValue(platform, out var name) ? name : platform;

    /// <summary>
    /// 旧配置文件没有 PlatformSettings，用扁平字段给每个平台各播种一份，
    /// 用户已经调好的阈值会平滑带进两个标签。
    /// </summary>
    private static PersistentAppSettings SeedPlatformSettings(PersistentAppSettings settings)
    {
        var platformSettings = new Dictionary<string, PlatformRoutingSettings>(
            settings.PlatformSettings,
            StringComparer.OrdinalIgnoreCase);
        var seed = settings.ToPlatformSettings();
        var seeded = false;
        foreach (var platform in RoutedPlatforms)
        {
            if (platformSettings.ContainsKey(platform))
            {
                continue;
            }

            platformSettings[platform] = seed;
            seeded = true;
        }

        return seeded ? settings with { PlatformSettings = platformSettings } : settings;
    }

    /// <summary>把主平台的阈值同步回扁平字段，CLI 和 Desktop 只认那几个字段。</summary>
    private static PersistentAppSettings SyncFlatRoutingFields(PersistentAppSettings settings)
    {
        var primary = IsRoutedPlatform(settings.Platform) ? settings.Platform : RoutedPlatforms[0];
        if (!settings.PlatformSettings.TryGetValue(primary, out var overrides) || overrides is null)
        {
            return settings;
        }

        return settings with
        {
            Platform = primary,
            RoutingMode = overrides.RoutingMode,
            GroupStickiness = overrides.GroupStickiness,
            MinimumPriceMultiplier = overrides.MinimumPriceMultiplier,
            MaximumPriceMultiplier = overrides.MaximumPriceMultiplier,
            ConfidenceImpact = overrides.ConfidenceImpact,
            MinimumConfidence = overrides.MinimumConfidence
        };
    }

    private void SetBusy(bool busy)
    {
        lock (_stateLock)
        {
            _isBusy = busy;
        }
    }

    private void SetError(Exception exception)
    {
        lock (_stateLock)
        {
            _status = SafeMessage(exception);
            _statusKind = "error";
        }
    }

    private static void ValidateSettings(SettingsUpdateRequest request)
    {
        if (!Uri.TryCreate(request.BaseUrl.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("站点地址无效，仅支持 HTTP 或 HTTPS。");
        }

        if (request.PollingIntervalSeconds is < 30 or > 3600)
        {
            throw new ArgumentOutOfRangeException(nameof(request.PollingIntervalSeconds), "轮询间隔必须在 30 到 3600 秒之间。");
        }

        foreach (var platform in request.Platforms)
        {
            var label = DisplayName(platform.Platform);
            if (platform.GroupStickiness < 0 || !double.IsFinite(platform.GroupStickiness))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(request.Platforms),
                    $"{label}：分组粘性必须是非负有限数值。");
            }

            if (platform.MinimumPriceMultiplier < 0 ||
                !double.IsFinite(platform.MinimumPriceMultiplier) ||
                !double.IsFinite(platform.MaximumPriceMultiplier) ||
                platform.MaximumPriceMultiplier < platform.MinimumPriceMultiplier)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(request.Platforms),
                    $"{label}：价格范围必须是非负有限数值，且最小值不能大于最大值。");
            }

            new BalancedRoutingPolicy
            {
                ConfidenceImpact = platform.ConfidenceImpact,
                MinimumConfidence = platform.MinimumConfidence
            }.Validate();
        }
    }

    private static PersistentAppSettings ApplyEnvironmentSettings(PersistentAppSettings settings)
    {
        var baseUrl = Environment.GetEnvironmentVariable("RICKTOKEN_BASE_URL");
        return string.IsNullOrWhiteSpace(baseUrl) ? settings : settings with { BaseUrl = baseUrl.Trim() };
    }

    private static PersistentCredentials ApplyEnvironmentCredentials(PersistentCredentials credentials) =>
        credentials with
        {
            Email = Environment.GetEnvironmentVariable("RICKTOKEN_EMAIL") ?? credentials.Email,
            Password = Environment.GetEnvironmentVariable("RICKTOKEN_PASSWORD") ?? credentials.Password,
            BearerToken = Environment.GetEnvironmentVariable("RICKTOKEN_TOKEN") ?? credentials.BearerToken,
            RefreshToken = Environment.GetEnvironmentVariable("RICKTOKEN_REFRESH_TOKEN") ?? credentials.RefreshToken,
            Cookie = Environment.GetEnvironmentVariable("RICKTOKEN_COOKIE") ?? credentials.Cookie,
            UserAgent = Environment.GetEnvironmentVariable("RICKTOKEN_USER_AGENT") ?? credentials.UserAgent
        };

    private static string DisplayPlan(ProviderStatus provider, GroupInfo group) =>
        string.IsNullOrWhiteSpace(provider.PlanType) ? group.Name : provider.PlanType;

    private static string FormatLatency(double? latency) =>
        latency is >= 0 and var value && double.IsFinite(value) ? $"{value:0} ms" : "未知";

    private static string SafeMessage(Exception exception) => exception switch
    {
        RickTokenApiException api => api.Message,
        HttpRequestException => "网络连接失败。",
        TaskCanceledException => "请求超时。",
        InvalidOperationException invalid => invalid.Message,
        ArgumentException argument => argument.Message,
        _ => "操作失败。"
    };

    private static string ReasonText(RouteDecisionReason reason) => reason switch
    {
        RouteDecisionReason.NoCandidate => "没有可用候选",
        RouteDecisionReason.InitialRoute => "已选择初始路由",
        RouteDecisionReason.CurrentRouteInvalid => "当前路由不可用",
        RouteDecisionReason.AlreadyOptimal => "当前路由已是最优",
        RouteDecisionReason.ScoreAdvantageTooSmall => "新候选优势不足，保持当前路由",
        RouteDecisionReason.BetterPrice => "发现更低价格",
        RouteDecisionReason.FasterForWeightedTradeoff => "发现更优速度与价格组合",
        _ => reason.ToString()
    };

    public override void Dispose()
    {
        ResetServices();
        _operationGate.Dispose();
        base.Dispose();
    }

    private sealed record PlatformRunState
    {
        public RoutingCycleResult? LastResult { get; init; }
        public string Status { get; init; } = "就绪";
        public string StatusKind { get; init; } = "neutral";
        public DateTimeOffset? LastUpdatedAt { get; init; }
    }
}
