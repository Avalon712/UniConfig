using System;
using MemoryPack;
using UnityEngine;

namespace UniConfig.Extensions
{
    [MemoryPackable]
    public readonly partial struct Range : IEquatable<Range>
    {
        public readonly float min;
        public readonly float max;

        public Range(float min, float max)
        {
            this.min = min;
            this.max = max;
        }

        public bool Include(float value)
        {
            return value >= min && value <= max;
        }

        public bool Include(in Range other)
        {
            return Include(other.min) && Include(other.max);
        }

        public bool TryIntersect(in Range other, out Range result)
        {
            result = new Range(Mathf.Max(min, other.min), Mathf.Min(min, other.max));
            return IsIntersected(other);
        }

        public Range Union(in Range other)
        {
            return new Range(Mathf.Min(min, other.min), Mathf.Max(max, other.max));
        }

        public bool IsIntersected(in Range other)
        {
            return Include(other.min) || Include(other.max);
        }
        
        public bool Equals(Range other)
        {
            return Mathf.Approximately(min, other.min) && Mathf.Approximately(max, other.max);
        }

        public override bool Equals(object obj)
        {
            return obj is Range other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(min, max);
        }

        public override string ToString()
        {
            return $"[{min:F2}, {max:F2}]";
        }
    }
}