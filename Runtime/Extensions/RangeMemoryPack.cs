using MemoryPack;
using MemoryPack.Formatters;
using UnityEngine;

namespace UniConfig.Extensions
{
    /// <summary>
    /// 与 MemoryPack.Unity 对 Vector3 的注册方式相同：非托管结构体使用 UnmanagedFormatter。
    /// </summary>
    public static class RangeMemoryPack
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        public static void RegisterFormatters()
        {
            if (MemoryPackFormatterProvider.IsRegistered<Range>())
                return;

            MemoryPackFormatterProvider.Register(new UnmanagedFormatter<Range>());
            MemoryPackFormatterProvider.Register(new UnmanagedArrayFormatter<Range>());
            MemoryPackFormatterProvider.Register(new ListFormatter<Range>());
            MemoryPackFormatterProvider.Register(new NullableFormatter<Range>());
        }
    }
}
