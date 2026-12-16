using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LmpAiRelay
{
    public sealed class BlackBoxSample
    {
        public string TimeUtc { get; set; } = "";
        public string Vessel { get; set; } = "";
        public string Body { get; set; } = "";
        public string Situation { get; set; } = "";
        public double AltitudeM { get; set; }
        public double SpeedMps { get; set; }
        public double Throttle { get; set; }
        public int Parts { get; set; }
        public double Hp { get; set; }
    }

    public sealed class BlackBoxReport
    {
        public string Player { get; set; } = "";
        public string Vessel { get; set; } = "";
        public string Body { get; set; } = "";
        public string Situation { get; set; } = "";
        public string Killer { get; set; } = "";
        public string Weapon { get; set; } = "";
        public string Reason { get; set; } = "";
        public string TimeUtc { get; set; } = "";
        public double DurationSeconds { get; set; }
        public double MaxSpeedMps { get; set; }
        public double MaxAltitudeM { get; set; }
        public double MinAltitudeM { get; set; }
        public int MaxParts { get; set; }
        public int MinParts { get; set; }
        public double LastSpeedMps { get; set; }
        public double LastAltitudeM { get; set; }
        public int SampleCount { get; set; }
        public List<BlackBoxSample> Samples { get; set; } = new List<BlackBoxSample>();
        public List<string> RecentEvents { get; set; } = new List<string>();
    }

    /// <summary>
    /// 每个玩家最近一段时间的飞行遥测环形缓冲区，用于坠机/击毁后的黑匣子复盘。
    /// </summary>
    public sealed class BlackBoxRecorder
    {
        private readonly ConcurrentDictionary<string, Queue<BlackBoxSample>> _samples =
            new ConcurrentDictionary<string, Queue<BlackBoxSample>>(StringComparer.OrdinalIgnoreCase);

        public void Add(string player, BlackBoxSample sample, int windowSeconds = 90, int maxSamples = 80)
        {
            if (string.IsNullOrWhiteSpace(player) || sample == null) return;

            var queue = _samples.GetOrAdd(player, _ => new Queue<BlackBoxSample>());
            lock (queue)
            {
                queue.Enqueue(sample);
                while (queue.Count > 0 &&
                       (DateTime.UtcNow - ParseUtc(queue.Peek().TimeUtc)).TotalSeconds > windowSeconds)
                    queue.Dequeue();
                while (queue.Count > maxSamples) queue.Dequeue();
            }
        }

        public BlackBoxReport Build(string player, string vesselId, string vesselName,
            string killer, string weapon, string reason, List<string> recentEvents)
        {
            var report = new BlackBoxReport
            {
                Player = player ?? "",
                Vessel = vesselName ?? "",
                Killer = killer ?? "",
                Weapon = weapon ?? "",
                Reason = reason ?? "",
                TimeUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
                RecentEvents = recentEvents ?? new List<string>()
            };

            if (string.IsNullOrWhiteSpace(player) ||
                !_samples.TryGetValue(player, out var queue))
                return report;

            List<BlackBoxSample> list;
            lock (queue)
            {
                list = queue.ToList();
            }

            if (!string.IsNullOrWhiteSpace(vesselId))
            {
                var matched = list.Where(s => string.Equals(s.Vessel, vesselName, StringComparison.OrdinalIgnoreCase)).ToList();
                if (matched.Count > 0) list = matched;
            }

            if (list.Count == 0) return report;

            report.SampleCount = list.Count;
            report.Body = list.Last().Body;
            report.Situation = list.Last().Situation;
            report.MaxSpeedMps = Math.Round(list.Max(s => s.SpeedMps), 1);
            report.MaxAltitudeM = Math.Round(list.Max(s => s.AltitudeM), 1);
            report.MinAltitudeM = Math.Round(list.Min(s => s.AltitudeM), 1);
            report.MaxParts = list.Max(s => s.Parts);
            report.MinParts = list.Min(s => s.Parts);
            report.LastSpeedMps = Math.Round(list.Last().SpeedMps, 1);
            report.LastAltitudeM = Math.Round(list.Last().AltitudeM, 1);
            report.DurationSeconds = Math.Round((DateTime.UtcNow - ParseUtc(list.First().TimeUtc)).TotalSeconds, 1);
            report.Samples = list.Skip(Math.Max(0, list.Count - 12)).Select(s => new BlackBoxSample
            {
                TimeUtc = s.TimeUtc,
                Vessel = s.Vessel,
                Body = s.Body,
                Situation = s.Situation,
                AltitudeM = Math.Round(s.AltitudeM, 1),
                SpeedMps = Math.Round(s.SpeedMps, 1),
                Throttle = Math.Round(s.Throttle, 2),
                Parts = s.Parts,
                Hp = Math.Round(s.Hp, 1)
            }).ToList();

            return report;
        }

        private static DateTime ParseUtc(string text)
        {
            DateTime value;
            return DateTime.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out value)
                ? value
                : DateTime.UtcNow;
        }
    }
}
