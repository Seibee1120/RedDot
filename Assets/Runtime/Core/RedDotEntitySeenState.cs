using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RedDotFramework
{
    /// <summary>
    /// 一个实体桶的可持久化已查看状态。
    /// watermark 是已知已查看的最高实体 ID；Seen 和 Unseen 保存显式例外。
    /// </summary>
    public sealed class RedDotEntitySeenState
    {
        private const string FormatVersion = "v1";

        public bool Initialized { get; set; }

        public long Watermark { get; set; }

        public HashSet<long> Seen { get; } = new();

        public HashSet<long> Unseen { get; } = new();

        public RedDotEntitySeenState Clone()
        {
            var clone = new RedDotEntitySeenState
            {
                Initialized = Initialized,
                Watermark = Watermark,
            };

            foreach (var id in Seen)
            {
                clone.Seen.Add(id);
            }

            foreach (var id in Unseen)
            {
                clone.Unseen.Add(id);
            }

            return clone;
        }

        public string Serialize()
        {
            var builder = new StringBuilder();
            builder.Append(FormatVersion);
            builder.Append('|');
            builder.Append(Initialized ? '1' : '0');
            builder.Append('|');
            builder.Append(Watermark.ToString(CultureInfo.InvariantCulture));
            builder.Append('|');
            AppendIds(builder, Seen);
            builder.Append('|');
            AppendIds(builder, Unseen);
            return builder.ToString();
        }

        public static RedDotEntitySeenState Deserialize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }

            var parts = value.Split('|');
            if (parts.Length != 5 || parts[0] != FormatVersion)
            {
                return null;
            }

            if (parts[1] != "0" && parts[1] != "1")
            {
                return null;
            }

            if (!long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var watermark) || watermark < 0)
            {
                return null;
            }

            var state = new RedDotEntitySeenState
            {
                Initialized = parts[1] == "1",
                Watermark = watermark,
            };

            if (!TryParseIds(parts[3], state.Seen) || !TryParseIds(parts[4], state.Unseen))
            {
                return null;
            }

            return state;
        }

        private static void AppendIds(StringBuilder builder, HashSet<long> ids)
        {
            var sorted = new List<long>(ids);
            sorted.Sort();
            for (var i = 0; i < sorted.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }

                builder.Append(sorted[i].ToString(CultureInfo.InvariantCulture));
            }
        }

        private static bool TryParseIds(string value, HashSet<long> target)
        {
            if (string.IsNullOrEmpty(value))
            {
                return true;
            }

            var parts = value.Split(',');
            foreach (var t in parts)
            {
                if (t.Length == 0)
                {
                    continue;
                }

                if (!long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                {
                    return false;
                }

                target.Add(id);
            }

            return true;
        }
    }
}
