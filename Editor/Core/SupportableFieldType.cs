namespace UniConfig.Editor
{
    /// <summary>
    /// 支持的配置类型（枚举序值写入磁盘，只能在末尾追加，不可插入/重排）。
    /// </summary>
    public enum SupportableFieldType
    {
        Int16,
        Int32,
        Int64,
        UInt16,
        UInt32,
        UInt64,
        Single,
        Double,
        Boolean,
        String,

        Array1D_Int16,
        Array1D_Int32,
        Array1D_Int64,
        Array1D_UInt16,
        Array1D_UInt32,
        Array1D_UInt64,
        Array1D_Boolean,
        Array1D_Single,
        Array1D_Double,

        Array2D_Int16,
        Array2D_Int32,
        Array2D_Int64,
        Array2D_UInt16,
        Array2D_UInt32,
        Array2D_UInt64,
        Array2D_Boolean,
        Array2D_Single,
        Array2D_Double,

        Vector2,
        Vector3,
        Vector4,
        Quaternion,
        Vector2Int,
        Vector3Int,
        Color,
        Color32,

        /// <summary>
        /// 自定义枚举（具体类型见 <see cref="ConfigField.enumTypeFullName"/>）。
        /// </summary>
        Enum,

        /// <summary>
        /// 动画曲线。单元格存文本，生成字段为 <c>UnityEngine.AnimationCurve</c>，
        /// 序列化依赖 MemoryPack.Unity 已注册的格式化器。
        /// </summary>
        AnimationCurve,

        /// <summary>
        /// <c>UniConfig.Extensions.Range</c>。单元格显示为 <c>[min~max]</c>。
        /// </summary>
        Range,

        /// <summary>
        /// 字符串一维数组。单元格用逗号分隔；元素含逗号时用双引号包起来，引号写成两个双引号。
        /// </summary>
        Array1D_String
    }
}
