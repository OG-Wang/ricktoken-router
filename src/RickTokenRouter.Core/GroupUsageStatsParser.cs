using System.Globalization;
using System.Text.Json;

namespace RickTokenRouter.Core;

internal static class GroupUsageStatsParser
{
    public static GroupUsageStatsPage Parse(JsonElement data, int requestedSampleLimit)
    {
        if (data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("items", out var itemsElement) ||
            itemsElement.ValueKind != JsonValueKind.Array)
        {
            throw new RickTokenApiException("实时用量响应缺少 items 数组。" );
        }

        var items = new List<GroupUsageStat>();
        foreach (var element in itemsElement.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object ||
                !TryReadInt64(element, "group_id", out var groupId) ||
                groupId <= 0)
            {
                continue;
            }

            items.Add(new GroupUsageStat
            {
                Code = ReadString(element, "code"),
                Platform = ReadString(element, "platform"),
                RateMultiplier = ReadDouble(element, "rate_multiplier") ?? double.NaN,
                AverageTtftMs = ReadDouble(element, "avg_ttft_ms"),
                SampleCount = ReadInt32(element, "sample_count") ?? 0,
                LastSampleAt = ReadDateTimeOffset(element, "last_sample_at"),
                GroupId = groupId,
                Samples = ReadSamples(element)
            });
        }

        var sampleLimit = ReadInt32(data, "sample_limit") is > 0 and var parsedLimit
            ? parsedLimit
            : requestedSampleLimit;
        return new GroupUsageStatsPage
        {
            Items = items,
            Total = ReadInt32(data, "total") ?? items.Count,
            SampleLimit = sampleLimit
        };
    }

    /// <summary>
    /// 解析 sub2api 供应商大厅（/api/v1/provider-hall/monitors）的响应。
    ///
    /// 大厅按设计不返回倍率（倍率是用户专属的），所以倍率由调用方从
    /// /api/v1/groups/available 取好后按 group_id 传进来。
    /// </summary>
    public static GroupUsageStatsPage ParseProviderHall(
        JsonElement data,
        IReadOnlyDictionary<long, double> rateByGroupId,
        int sampleLimit)
    {
        if (data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("items", out var itemsElement) ||
            itemsElement.ValueKind != JsonValueKind.Array)
        {
            throw new RickTokenApiException("供应商大厅响应缺少 items 数组。");
        }

        var items = new List<GroupUsageStat>();
        foreach (var element in itemsElement.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object ||
                !TryReadInt64(element, "group_id", out var groupId) ||
                groupId <= 0)
            {
                continue;
            }

            var probes = ReadTimeline(element, sampleLimit);

            // 刻意只统计测到了首 token 的探测点：探测失败的点没有 ttft_ms，
            // 于是一个持续故障的分组的 LastSampleAt 会停在故障前那一刻，
            // 被下游的新鲜度衰减自然淘汰。用 last_checked_at 就没有这个效果——
            // 探测失败照样刷新它，故障分组会顶着一个漂亮的历史均值继续参与路由。
            double? averageTtft = probes.Count > 0
                ? probes.Average(probe => probe.Latency)
                : ReadDouble(element, "primary_ttft_ms");
            var lastSampleAt = probes.Count > 0
                ? probes.Max(probe => probe.Timestamp)
                : ReadDateTimeOffset(element, "last_checked_at");

            items.Add(new GroupUsageStat
            {
                Code = ReadString(element, "group_name"),
                Platform = ReadString(element, "platform"),
                RateMultiplier = rateByGroupId.TryGetValue(groupId, out var rate)
                    ? rate
                    : double.NaN,
                AverageTtftMs = averageTtft,
                SampleCount = probes.Count,
                LastSampleAt = lastSampleAt,
                GroupId = groupId,

                // 刻意留空。填了它 GroupUsageEstimator 会走 EstimateRawSamples，
                // 那条路只保留 age <= MaximumStatusAge 的点，按 20 分钟探测间隔
                // 有效样本只剩两三个，置信度会塌到 0.1 左右。走聚合路（由上面的
                // AverageTtftMs + SampleCount 驱动）才和 RickToken 的口径一致。
                Samples = []
            });
        }

        return new GroupUsageStatsPage
        {
            Items = items,
            Total = items.Count,
            SampleLimit = sampleLimit
        };
    }

    /// <summary>取最近 <paramref name="limit"/> 个测到了首 token 的探测点。</summary>
    private static List<(DateTimeOffset Timestamp, double Latency)> ReadTimeline(
        JsonElement parent,
        int limit)
    {
        if (!parent.TryGetProperty("timeline", out var timeline) ||
            timeline.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var points = new List<(DateTimeOffset Timestamp, double Latency)>();
        foreach (var point in timeline.EnumerateArray())
        {
            if (point.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var timestamp = ReadDateTimeOffset(point, "checked_at");
            var latency = ReadDouble(point, "ttft_ms");
            if (timestamp is not null && latency is > 0 && double.IsFinite(latency.Value))
            {
                points.Add((timestamp.Value, latency.Value));
            }
        }

        return points
            .OrderByDescending(point => point.Timestamp)
            .Take(limit)
            .ToList();
    }

    private static string ReadString(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var value) ||
            value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return string.Empty;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : value.ToString();
    }

    private static double? ReadDouble(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number))
        {
            return number;
        }

        return value.ValueKind == JsonValueKind.String &&
               double.TryParse(
                   value.GetString(),
                   NumberStyles.Float,
                   CultureInfo.InvariantCulture,
                   out number)
            ? number
            : null;
    }

    private static int? ReadInt32(JsonElement parent, string propertyName)
    {
        var number = ReadDouble(parent, propertyName);
        return number is >= int.MinValue and <= int.MaxValue &&
               number.Value == Math.Truncate(number.Value)
            ? (int)number.Value
            : null;
    }

    private static bool TryReadInt64(JsonElement parent, string propertyName, out long result)
    {
        result = 0;
        var number = ReadDouble(parent, propertyName);
        if (number is < long.MinValue or > long.MaxValue ||
            number is null ||
            number.Value != Math.Truncate(number.Value))
        {
            return false;
        }

        result = (long)number.Value;
        return true;
    }

    private static DateTimeOffset? ReadDateTimeOffset(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(
                value.GetString(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var timestamp))
        {
            return timestamp;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var unixTime))
        {
            return null;
        }

        try
        {
            return Math.Abs(unixTime) >= 100_000_000_000
                ? DateTimeOffset.FromUnixTimeMilliseconds(unixTime)
                : DateTimeOffset.FromUnixTimeSeconds(unixTime);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static List<GroupUsageSample> ReadSamples(JsonElement parent)
    {
        if (!parent.TryGetProperty("samples", out var samples) ||
            samples.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<GroupUsageSample>();
        foreach (var sample in samples.EnumerateArray())
        {
            if (sample.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var timestamp = ReadFirstDateTimeOffset(
                sample,
                "timestamp",
                "sample_at",
                "created_at",
                "called_at",
                "time");
            var latency = ReadFirstDouble(
                sample,
                "ttft_ms",
                "first_token_latency_ms",
                "firstTokenLatencyMs",
                "latency_ms");
            if (timestamp is not null && latency is > 0 && double.IsFinite(latency.Value))
            {
                result.Add(new GroupUsageSample
                {
                    Timestamp = timestamp,
                    FirstTokenLatencyMs = latency
                });
            }
        }

        return result;
    }

    private static double? ReadFirstDouble(JsonElement parent, params string[] names)
    {
        foreach (var name in names)
        {
            var value = ReadDouble(parent, name);
            if (value is not null)
            {
                return value;
            }
        }

        return null;
    }

    private static DateTimeOffset? ReadFirstDateTimeOffset(JsonElement parent, params string[] names)
    {
        foreach (var name in names)
        {
            var value = ReadDateTimeOffset(parent, name);
            if (value is not null)
            {
                return value;
            }
        }

        return null;
    }
}
