using RickTokenRouter.Core;

namespace RickTokenRouter.Web;

public sealed record LoginRequest(string? Password);

/// <summary>单个平台的路由阈值，来自界面上「当前平台」区块。</summary>
public sealed record PlatformSettingsUpdate(
    string Platform,
    RoutingMode RoutingMode,
    double GroupStickiness,
    double MinimumPriceMultiplier,
    double MaximumPriceMultiplier,
    double ConfidenceImpact,
    double MinimumConfidence);

public sealed record SettingsUpdateRequest(
    string BaseUrl,
    string Email,
    string? Password,
    string? BearerToken,
    bool ClearPassword,
    bool ClearBearerToken,
    int PollingIntervalSeconds,
    bool PersistCredentials,
    AppThemeMode ThemeMode,
    AppLanguage Language,
    long[] SelectedKeyIds,
    long[] BlacklistedGroupIds,
    PlatformSettingsUpdate[] Platforms);

public sealed record ManualRouteRequest(long GroupId, string Platform);
public sealed record AutoRoutingRequest(bool Enabled);

public sealed record WebDashboard(
    WebSettings Settings,
    IReadOnlyList<WebPlatformView> Platforms,
    bool IsBusy,
    bool AutoRouting,
    string Status,
    string StatusKind,
    string ConnectionSummary,
    DateTimeOffset? LastUpdatedAt);

/// <summary>跨平台共享的设置。选中的 Key 之所以能共享，是因为 Key 按所属分组的平台天然分区。</summary>
public sealed record WebSettings(
    string BaseUrl,
    string Email,
    bool HasPassword,
    bool HasBearerToken,
    int PollingIntervalSeconds,
    bool PersistCredentials,
    bool CanPersistCredentials,
    string CredentialProtection,
    AppThemeMode ThemeMode,
    AppLanguage Language,
    long[] SelectedKeyIds,
    long[] BlacklistedGroupIds);

public sealed record WebPlatformView(
    string Platform,
    string DisplayName,
    WebPlatformSettings Settings,
    IReadOnlyList<WebProviderRow> Providers,
    IReadOnlyList<WebGroupRow> Groups,
    IReadOnlyList<WebKeyRow> Keys,
    string Status,
    string StatusKind,
    string CandidateSummary,
    DateTimeOffset? LastUpdatedAt);

public sealed record WebPlatformSettings(
    RoutingMode RoutingMode,
    double GroupStickiness,
    double MinimumPriceMultiplier,
    double MaximumPriceMultiplier,
    double ConfidenceImpact,
    double MinimumConfidence);

public sealed record WebProviderRow(
    string ProviderId,
    long? GroupId,
    string Plan,
    double? Multiplier,
    double? Latency,
    double? Confidence,
    int SampleCount,
    double? WeightedScore,
    string State,
    DateTimeOffset? CheckedAt,
    bool CanManualRoute,
    bool Recommended);

public sealed record WebGroupRow(
    long Id,
    string Name,
    string Platform,
    string Status,
    bool Blacklisted);

public sealed record WebKeyRow(
    long Id,
    string Name,
    string Status,
    long? GroupId,
    string GroupName,
    bool Selected);
