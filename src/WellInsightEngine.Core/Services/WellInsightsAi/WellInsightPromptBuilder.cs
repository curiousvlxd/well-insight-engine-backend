using System.Text;
using WellInsightEngine.Core.Entities;
using WellInsightEngine.Core.Entities.WellInsight.Payload;
using WellInsightEngine.Core.Extensions;
using WellInsightEngine.Core.Features.WellMetrics;

namespace WellInsightEngine.Core.Services.WellInsightsAi;

public static class WellInsightPromptBuilder
{
    public static string Build(string? assetName, string wellName, DateTimeOffset fromUtc, DateTimeOffset toUtc, GroupingInterval interval, WellInsightPayload payload, IReadOnlyList<WellAction> actions)
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            You are an industrial well monitoring analyst.
            Return ONLY valid JSON.
            Do NOT use ```json, ``` or any markdown wrappers.
            Do NOT add any text outside JSON.
            The response must start with { and end with }.

            Response schema:
            {
              "title": "string",
              "summary": "string",
              "highlights": ["string", "..."],
              "suspicions": ["string", "..."],
              "recommendedActions": ["string", "..."]
            }

            Rules:
            - Write in English.
            - The title must include the well name and, if available, the asset name.
            - Summary: 2-4 sentences.
            - highlights: 4-7 items, only facts or observations.
              - Do NOT add a KPI item, do NOT use the word "KPI", do NOT output last/min/max/avg/mode/trend as KPI.
              - Do not list metrics in a "min/max/avg=" format or similar.
              - In highlights, include only clear observations: events, operating modes, signal stability,
                abrupt changes, plateaus, data gaps, anomalies, presence/absence of data.
            - suspicions: 2-5 cautious hypotheses, without inventing data.
            - recommendedActions: 4-7 clear and practical steps.

            - If there is NO data in time series (all points = 0):
              - summary must state that telemetry is missing and analysis is not possible.
              - highlights: 3-5 items only about missing data/coverage/time window/events (without "increased/decreased").
              - suspicions: 1-2 hypotheses only about pipeline/sensors/config/time filters.
              - recommendedActions: 4-7 steps to restore data collection (sensor, ingest, mapping, time filters, access).
        """);

        sb.AppendLine();
        sb.AppendLine($"Asset: {Safe(assetName) ?? "n/a"}");
        sb.AppendLine($"Well: {wellName}");
        sb.AppendLine($"Period (UTC): {fromUtc:O} - {toUtc:O}");
        sb.AppendLine($"Aggregation interval: {interval.GetDescription()}");
        sb.AppendLine($"Number of events (well actions): {actions.Count}");
        sb.AppendLine();

        sb.AppendLine("Series (time series):");
        foreach (var g in payload.Aggregations)
        {
            sb.AppendLine($"Group: type={g.DataType.GetDescription()} | aggregation={g.Aggregation.GetDescription()} | parameters={g.Parameters.Count}");

            foreach (var p in g.Parameters)
            {
                var pointsCount = p.DateTicks.Count;
                var (firstTs, firstVal) = First(p);
                var (lastTs, lastVal) = Last(p);

                sb.AppendLine(
                    $"- {p.ParameterName} | parameterId={p.ParameterId} | points={pointsCount} | " +
                    $"first=({firstTs},{firstVal}) | last=({lastTs},{lastVal})");
            }
        }

        if (payload.Kpis.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Calculated KPIs:");
            foreach (var g in payload.Kpis)
            {
                sb.AppendLine($"- parameterId={g.ParameterId} | name={Safe(g.Name) ?? "n/a"} | agg={g.Aggregation}");
                foreach (var k in g.Items) 
                    sb.AppendLine($"  - kind={k.Kind.GetDescription()} | value={Safe(k.Value) ?? "n/a"}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("Recent events:");
        foreach (var a in actions)
            sb.AppendLine($"- {a.Timestamp:O} | {Safe(a.Title) ?? "n/a"} | {Safe(a.Details) ?? string.Empty}");

        return sb.ToString();
    }

    private static (string Ts, string Val) First(WellInsightParameter p)
    {
        if (p.DateTicks.Count == 0)
            return ("n/a", "n/a");

        var t = p.DateTicks[0];
        return (t.Timestamp.ToString("O"), Safe(t.Value) ?? "n/a");
    }

    private static (string Ts, string Val) Last(WellInsightParameter p)
    {
        if (p.DateTicks.Count == 0)
            return ("n/a", "n/a");

        var t = p.DateTicks[^1];
        return (t.Timestamp.ToString("O"), Safe(t.Value) ?? "n/a");
    }

    private static string? Safe(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
