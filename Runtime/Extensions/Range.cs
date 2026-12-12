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

        public float length => max - min;
        
        public Range(float min, float max)
        {
            this.min = Mathf.Min(min, max);
            this.max = Mathf.Max(min, max);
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

        /// <summary>
        /// 获取区间范围内的一个随机值
        /// </summary>
        /// <returns></returns>
        public float GetValue()
        {
            return UnityEngine.Random.Range(min, max + 0.0000001f);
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