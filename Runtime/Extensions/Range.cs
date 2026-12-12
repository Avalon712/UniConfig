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
            if (!IsIntersected(other))
            {
                result = default;
                return false;
            }

            result = new Range(Mathf.Max(min, other.min), Mathf.Min(max, other.max));
            return true;
        }

        public Range Union(in Range other)
        {
            return new Range(Mathf.Min(min, other.min), Mathf.Max(max, other.max));
        }

        public bool IsIntersected(in Range other)
        {
            return min <= other.max && other.min <= max;
        }

        /// <summary>
        /// 获取区间范围内的一个随机值
        /// </summary>
        /// <returns></returns>
        public float GetValue()
        {
            return UnityEngine.Random.Range(min, max);
        }

        public bool Equals(Range other)
        {
            return min.Equals(other.min) && max.Equals(other.max);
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