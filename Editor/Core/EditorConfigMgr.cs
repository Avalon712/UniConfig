#region

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using MemoryPack;
using UnityEditor;
using UnityEngine;

#endregion

namespace UniConfig.Editor
{
    public static class EditorConfigMgr
    {
        private const string PendingExportSessionKey = "UniConfig.PendingExportAfterReload";

        /// <summary>
        /// 所有的模块，key=moduleName
        /// </summary>
        private static readonly Dictionary<string, ConfigModule> _modules = new();

        /// <summary>
        /// 所有可用的导出器, key=typeFullName
        /// </summary>
        private static readonly Dictionary<string, IConfigExporter> _configExporters = new();

        private static bool _loaded;

        /// <summary>Agent 或其他外部写入保存后通知已打开的配置窗口刷新。</summary>
        public static event Action EditorDataChanged;

        public static void NotifyEditorDataChanged()
        {
            EditorDataChanged?.Invoke();
        }

        static EditorConfigMgr()
        {
            EnsureMemoryPackUnityFormatters();
            TypeCache.TypeCollection collection = TypeCache.GetTypesDerivedFrom<IConfigExporter>();
            foreach (Type type in collection)
                if (type != null && !type.IsAbstract)
                    _configExporters[type.FullName] = (IConfigExporter)Activator.CreateInstance(type);
        }

        public static IReadOnlyDictionary<string, ConfigModule> Modules
        {
            get
            {
                EnsureLoaded();
                return _modules;
            }
        }

        public static IReadOnlyDictionary<string, IConfigExporter> Exporters => _configExporters;

        public static IEnumerable<string> ExporterTypeNames => _configExporters.Keys;

        public static void EnsureLoaded()
        {
            if (!_loaded)
                LoadAll();
        }

        public static void LoadAll()
        {
            _modules.Clear();
            ConfigPaths.EnsureDirectory(ConfigPaths.ConfigRoot);

            if (!Directory.Exists(ConfigPaths.ConfigRoot))
            {
                _loaded = true;
                return;
            }

            foreach (string moduleDir in Directory.GetDirectories(ConfigPaths.ConfigRoot))
            {
                string moduleName = Path.GetFileName(moduleDir);
                if (string.IsNullOrEmpty(moduleName)) continue;

                try
                {
                    ConfigModule module = LoadModuleFromDisk(moduleName);
                    _modules[moduleName] = module;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[UniConfig] 加载模块失败 {moduleName}: {ex.Message}");
                }
            }

            _loaded = true;
        }

        public static void Reload()
        {
            _loaded = false;
            LoadAll();
        }

        public static ConfigModule GetModule(string moduleName)
        {
            EnsureLoaded();
            return _modules.TryGetValue(moduleName, out ConfigModule module) ? module : null;
        }

        public static ConfigModule CreateModule(string moduleName, string exporterTypeFullName = null)
        {
            EnsureLoaded();
            ValidateIdentifier(moduleName, "模块名");

            if (_modules.ContainsKey(moduleName))
                throw new InvalidOperationException($"模块已存在: {moduleName}");

            exporterTypeFullName = ResolveExporterTypeFullName(exporterTypeFullName);

            ConfigModule module = new()
            {
                moduleName = moduleName,
                exporterTypeFullName = exporterTypeFullName
            };
            _modules[moduleName] = module;
            SaveModule(module);
            return module;
        }

        public static void DeleteModule(string moduleName)
        {
            EnsureLoaded();
            if (!_modules.Remove(moduleName))
                return;
            ConfigRawStorage.DeleteModuleDirectory(moduleName);
            UniConfigEditorSettings.instance.RemoveVisibleColumnsForModule(moduleName);
            UniConfigEditorSettings.instance.RemoveColorTagVisibilityForModule(moduleName);
            UniConfigEditorSettings.instance.RemoveRowReorderForModule(moduleName);
            UniConfigEditorSettings.instance.RemoveRowDeleteForModule(moduleName);
            UniConfigEditorSettings.instance.RemovePinHeaderForModule(moduleName);
            UniConfigEditorSettings.instance.RemovePageSizeForModule(moduleName);
            UniConfigEditorSettings.instance.RemoveColumnWidthsForModule(moduleName);
            ExternalConfigEditor.NotifyEditorDataChanged();
        }

        public static ConfigTable CreateTable(string moduleName, string tableName, bool misc = false)
        {
            EnsureLoaded();
            ConfigModule module = RequireModule(moduleName);
            ValidateIdentifier(tableName, "表名");
            if (misc && MiscTableSchema.IsForbiddenTableName(tableName))
                throw new InvalidOperationException($"杂项表名不是可用的 C# 标识符: {tableName}");

            if (module.FindTable(tableName) != null)
                throw new InvalidOperationException($"表已存在: {moduleName}/{tableName}");
            ConfigTable sameName = FindTable(tableName);
            if (sameName != null)
                throw new InvalidOperationException(
                    $"表名必须全局唯一: 「{tableName}」已存在于模块 {sameName.moduleName}");

            ConfigTable table = new()
            {
                moduleName = moduleName,
                tableName = tableName,
                mapCsharpTypeFullName = string.Empty,
                tableId = 0,
                dataLoaded = true,
                cachedRowCount = 0,
                misc = misc
            };
            module.tables.Add(table);
            if (misc)
                MiscTableSchema.EnsureColumns(table);
            else
                EnsureAutoRowId(table);
            SaveModule(module);
            SaveTable(table);
            return table;
        }

        public static void DeleteTable(string moduleName, string tableName)
        {
            EnsureLoaded();
            ConfigModule module = RequireModule(moduleName);
            ConfigTable table = module.FindTable(tableName);
            if (table == null) return;

            module.tables.Remove(table);
            ConfigRawStorage.DeleteTableFile(moduleName, tableName);
            SaveModule(module);
            UniConfigEditorSettings.instance.RemoveVisibleColumns(moduleName, tableName);
            UniConfigEditorSettings.instance.RemoveColorTagVisibility(moduleName, tableName);
            UniConfigEditorSettings.instance.RemoveRowReorder(moduleName, tableName);
            UniConfigEditorSettings.instance.RemoveRowDelete(moduleName, tableName);
            UniConfigEditorSettings.instance.RemovePinHeader(moduleName, tableName);
            UniConfigEditorSettings.instance.RemovePageSize(moduleName, tableName);
            UniConfigEditorSettings.instance.RemoveColumnWidths(moduleName, tableName);
            ExternalConfigEditor.NotifyEditorDataChanged();
        }

        /// <summary>
        /// 把刚从列表和磁盘删掉的表按原对象写回去。空行仍留在内存里，和删除前一致。
        /// </summary>
        public static void RestoreDeletedTable(string moduleName, ConfigTable table, int index)
        {
            EnsureLoaded();
            if (table == null)
                throw new ArgumentNullException(nameof(table));
            ConfigModule module = RequireModule(moduleName);
            if (module.FindTable(table.tableName) != null)
                throw new InvalidOperationException($"表已存在: {moduleName}/{table.tableName}");

            module.tables ??= new List<ConfigTable>();
            if (index < 0 || index > module.tables.Count)
                index = module.tables.Count;
            table.moduleName = moduleName;
            module.tables.Insert(index, table);
            SaveModule(module);
            if (table.dataLoaded)
            {
                table.items ??= new List<ConfigItem>();
                ConfigRawStorage.SaveTable(table);
                table.cachedRowCount = table.items.Count;
            }

            ExternalConfigEditor.NotifyEditorDataChanged();
        }

        /// <summary>
        /// 把刚删掉的模块按原对象登记回来，并重写模块目录。
        /// </summary>
        public static void RestoreDeletedModule(ConfigModule module)
        {
            EnsureLoaded();
            if (module == null || string.IsNullOrEmpty(module.moduleName))
                throw new ArgumentException("模块无效", nameof(module));
            if (_modules.ContainsKey(module.moduleName))
                throw new InvalidOperationException($"模块已存在: {module.moduleName}");

            _modules[module.moduleName] = module;
            SaveModule(module);
            ExternalConfigEditor.BeginSaveBatch();
            try
            {
                if (module.tables != null)
                {
                    for (int i = 0; i < module.tables.Count; i++)
                    {
                        ConfigTable table = module.tables[i];
                        if (table == null || !table.dataLoaded)
                            continue;
                        table.moduleName = module.moduleName;
                        table.items ??= new List<ConfigItem>();
                        ConfigRawStorage.SaveTable(table);
                        table.cachedRowCount = table.items.Count;
                    }
                }
            }
            finally
            {
                ExternalConfigEditor.EndSaveBatch();
            }

            ExternalConfigEditor.NotifyEditorDataChanged();
        }

        public static void RenameTable(string moduleName, string oldName, string newName)
        {
            EnsureLoaded();
            ValidateIdentifier(newName, "表名");
            ConfigModule module = RequireModule(moduleName);
            ConfigTable table = module.FindTable(oldName)
                                ?? throw new InvalidOperationException($"表不存在: {moduleName}/{oldName}");
            if (module.FindTable(newName) != null)
                throw new InvalidOperationException($"表已存在: {moduleName}/{newName}");
            if (table.misc && MiscTableSchema.IsForbiddenTableName(newName))
                throw new InvalidOperationException($"杂项表名不是可用的 C# 标识符: {newName}");

            ConfigRawStorage.RenameTableFiles(moduleName, oldName, newName);
            table.tableName = newName;
            if (!string.IsNullOrEmpty(table.mapCsharpTypeFullName))
                table.mapCsharpTypeFullName = BuildTypeFullName(table);

            if (table.dataLoaded)
                SaveTable(table);
            SaveModule(module);
            UniConfigEditorSettings.instance.RenameVisibleColumnsTable(moduleName, oldName, newName);
            UniConfigEditorSettings.instance.RenameColorTagVisibilityTable(moduleName, oldName, newName);
            UniConfigEditorSettings.instance.RenameRowReorderTable(moduleName, oldName, newName);
            UniConfigEditorSettings.instance.RenameRowDeleteTable(moduleName, oldName, newName);
            UniConfigEditorSettings.instance.RenamePinHeaderTable(moduleName, oldName, newName);
            UniConfigEditorSettings.instance.RenamePageSizeTable(moduleName, oldName, newName);
            UniConfigEditorSettings.instance.RenameColumnWidthsTable(moduleName, oldName, newName);
            if (!table.dataLoaded)
                ExternalConfigEditor.NotifyEditorDataChanged();
        }

        public static void RenameModule(string oldName, string newName)
        {
            EnsureLoaded();
            ValidateIdentifier(newName, "模块名");
            ConfigModule module = RequireModule(oldName);
            if (string.Equals(oldName, newName, StringComparison.Ordinal))
                return;
            if (_modules.ContainsKey(newName))
                throw new InvalidOperationException($"模块已存在: {newName}");

            string oldDir = ConfigPaths.GetModuleDirectory(oldName);
            string newDir = ConfigPaths.GetModuleDirectory(newName);
            if (Directory.Exists(newDir))
                throw new InvalidOperationException($"目标模块目录已存在: {newDir}");

            _modules.Remove(oldName);
            module.moduleName = newName;
            foreach (ConfigTable table in module.tables)
                table.moduleName = newName;
            _modules[newName] = module;

            if (Directory.Exists(oldDir))
                Directory.Move(oldDir, newDir);

            UniConfigEditorSettings.instance.RenameVisibleColumnsModule(oldName, newName);
            UniConfigEditorSettings.instance.RenameColorTagVisibilityModule(oldName, newName);
            UniConfigEditorSettings.instance.RenameRowReorderModule(oldName, newName);
            UniConfigEditorSettings.instance.RenameRowDeleteModule(oldName, newName);
            UniConfigEditorSettings.instance.RenamePinHeaderModule(oldName, newName);
            UniConfigEditorSettings.instance.RenamePageSizeModule(oldName, newName);
            UniConfigEditorSettings.instance.RenameColumnWidthsModule(oldName, newName);
            SaveModule(module);
            ExternalConfigEditor.BeginSaveBatch();
            try
            {
                foreach (ConfigTable table in module.tables)
                    if (table.dataLoaded)
                        SaveTable(table);
            }
            finally
            {
                ExternalConfigEditor.EndSaveBatch();
            }
        }

        public static string GenerateUniqueModuleName(string baseName = "NewModule")
        {
            EnsureLoaded();
            if (!_modules.ContainsKey(baseName))
                return baseName;
            int i = 1;
            while (_modules.ContainsKey(baseName + i))
                i++;
            return baseName + i;
        }

        public static string GenerateUniqueTableName(string moduleName, string baseName = "NewTable")
        {
            EnsureLoaded();
            ConfigModule module = RequireModule(moduleName);
            if (module.FindTable(baseName) == null)
                return baseName;
            int i = 1;
            while (module.FindTable(baseName + i) != null)
                i++;
            return baseName + i;
        }

        public static void SetModuleExporter(string moduleName, string exporterTypeFullName)
        {
            EnsureLoaded();
            ConfigModule module = RequireModule(moduleName);
            if (!_configExporters.ContainsKey(exporterTypeFullName))
                throw new InvalidOperationException($"未知导出器: {exporterTypeFullName}");
            module.exporterTypeFullName = exporterTypeFullName;
            SaveModule(module);
        }

        public static void SaveModule(ConfigModule module)
        {
            if (module == null) throw new ArgumentNullException(nameof(module));
            ModuleMetaSerializer.Save(module);
        }

        /// <returns>被跳过的空行数量</returns>
        public static int SaveTable(ConfigTable table, bool updateModuleMeta = true)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));
            if (!table.dataLoaded)
                throw new InvalidOperationException($"表 {table.moduleName}/{table.tableName} 数据尚未加载，无法保存");

            if (table.misc)
                MiscTableSchema.EnsureColumns(table);

            int removed = RemoveEmptyItems(table);
            EnsureAutoRowId(table);
            ConfigRawStorage.SaveTable(table);
            table.cachedRowCount = table.items.Count;

            if (updateModuleMeta)
            {
                ConfigModule module = GetModule(table.moduleName);
                if (module != null)
                    SaveModule(module);
            }

            if (removed > 0)
                Debug.Log($"[UniConfig] 保存 {table.moduleName}/{table.tableName} 时已跳过 {removed} 行空数据");

            ExternalConfigEditor.NotifyEditorDataChanged();
            return removed;
        }

        /// <summary>
        /// 移除所有列均为 null / 空白的数据行，返回移除数量。
        /// </summary>
        public static int RemoveEmptyItems(ConfigTable table)
        {
            if (table?.items == null || table.items.Count == 0)
                return 0;

            int removed = 0;
            for (int i = table.items.Count - 1; i >= 0; i--)
            {
                ConfigItem item = table.items[i];
                bool empty = table.misc
                    ? item == null ||
                      (string.IsNullOrWhiteSpace(item.GetValue(MiscTableSchema.NameField)) &&
                       string.IsNullOrWhiteSpace(item.GetValue(MiscTableSchema.ValueField)))
                    : item == null || item.IsEmpty(table.fields);
                if (empty)
                {
                    table.items.RemoveAt(i);
                    removed++;
                }
            }

            return removed;
        }

        /// <returns>所有已加载表合计跳过的空行数量</returns>
        public static int SaveAll()
        {
            EnsureLoaded();
            ExternalConfigEditor.BeginSaveBatch();
            try
            {
                int removed = 0;
                foreach (ConfigModule module in _modules.Values)
                {
                    foreach (ConfigTable table in module.tables)
                    {
                        if (!table.dataLoaded)
                            continue;
                        removed += SaveTable(table, false);
                    }

                    SaveModule(module);
                }

                return removed;
            }
            finally
            {
                ExternalConfigEditor.EndSaveBatch();
            }
        }

        /// <summary>
        /// 勾选「自动创建 id 字段」后，为全部表补上 id 并把值矫正为当前行号，然后保存。
        /// </summary>
        public static void ApplyAutoRowIds()
        {
            if (!UniConfigEditorSettings.instance.autoRowIdField)
                return;

            EnsureLoaded();
            ExternalConfigEditor.BeginSaveBatch();
            try
            {
                foreach (ConfigModule module in _modules.Values)
                {
                    if (module?.tables == null) continue;
                    foreach (ConfigTable table in module.tables)
                    {
                        if (table == null) continue;
                        EnsureTableDataLoaded(table);
                        if (!table.dataLoaded) continue;
                        EnsureAutoRowId(table);
                        SaveTable(table);
                    }
                }
            }
            finally
            {
                ExternalConfigEditor.EndSaveBatch();
            }
        }

        /// <summary>
        /// 设置开启时保证表含有 int 字段 id，且每一行的值等于行号（从 1 开始）。
        /// </summary>
        /// <returns>字段结构或单元格是否发生变化</returns>
        public static bool EnsureAutoRowId(ConfigTable table)
        {
            if (table == null || table.misc || !UniConfigEditorSettings.instance.autoRowIdField)
                return false;

            table.fields ??= new List<ConfigField>();
            bool changed = false;
            int index = table.GetFieldIndex(UniConfigEditorSettings.AutoRowIdFieldName);
            if (index < 0)
            {
                table.fields.Insert(0, new ConfigField(UniConfigEditorSettings.AutoRowIdFieldName,
                    SupportableFieldType.Int32));
                changed = true;
            }
            else
            {
                ConfigField field = table.fields[index];
                if (field.type != SupportableFieldType.Int32 || !string.IsNullOrEmpty(field.enumTypeFullName))
                {
                    field.type = SupportableFieldType.Int32;
                    field.enumTypeFullName = string.Empty;
                    changed = true;
                }
            }

            if (table.items == null)
                return changed;

            for (int i = 0; i < table.items.Count; i++)
            {
                ConfigItem item = table.items[i];
                if (item == null) continue;
                string expect = (i + 1).ToString(CultureInfo.InvariantCulture);
                if (string.Equals(item.GetValue(UniConfigEditorSettings.AutoRowIdFieldName), expect,
                        StringComparison.Ordinal))
                    continue;
                item.SetValue(UniConfigEditorSettings.AutoRowIdFieldName, expect);
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// 请求异步加载表数据。可安全在 UI 线程反复调用。
        /// </summary>
        public static void RequestTableDataLoad(ConfigTable table, Action onCompleted = null)
        {
            if (table == null)
            {
                onCompleted?.Invoke();
                return;
            }

            if (table.dataLoaded)
            {
                onCompleted?.Invoke();
                return;
            }

            if (table.isLoading)
                return;

            table.isLoading = true;
            string moduleName = table.moduleName;
            string tableName = table.tableName;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                ConfigTable loaded = null;
                Exception error = null;
                try
                {
                    if (ConfigRawStorage.TryFindTableFile(moduleName, tableName, out string _) ||
                        ConfigPaths.GetExistingShardPaths(moduleName, tableName).Count > 0)
                        loaded = ConfigRawStorage.LoadTable(moduleName, tableName);
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                EditorApplication.delayCall += () =>
                {
                    ApplyLoadedTableData(moduleName, tableName, loaded, error);
                    onCompleted?.Invoke();
                };
            });
        }

        /// <summary>
        /// 同步确保表数据已加载（导出 / 生成等场景）。
        /// </summary>
        public static void EnsureTableDataLoaded(ConfigTable table)
        {
            if (table == null || table.dataLoaded)
                return;

            if (ConfigRawStorage.TryFindTableFile(table.moduleName, table.tableName, out _) ||
                ConfigPaths.GetExistingShardPaths(table.moduleName, table.tableName).Count > 0)
            {
                ConfigTable loaded = ConfigRawStorage.LoadTable(table.moduleName, table.tableName);
                ApplyLoadedTableData(table.moduleName, table.tableName, loaded, null);
            }
            else
            {
                table.items = new List<ConfigItem>();
                table.dataLoaded = true;
                table.isLoading = false;
                table.cachedRowCount = 0;
            }
        }

        /// <summary>刚生成的 C# 还要等编译，导出被推迟到域重载之后。</summary>
        public static bool ExportWaitsForCompile => SessionState.GetBool(PendingExportSessionKey, false);

        public static string GenerateCsharp()
        {
            EnsureLoaded();
            UniConfigEditorSettings settings = UniConfigEditorSettings.instance;
            CsharpConfigFileGenerator generator = new(
                new List<ConfigModule>(_modules.Values),
                settings.rootNamespace,
                settings.csharpExportDirectory);
            (string path, bool changed) = generator.Generate();
            SaveAll();
            QueueExportAfterCsharp(changed);
            return path;
        }

        /// <summary>
        /// 生成结束后接着导出。脚本有变化或类型还没编译进来时，等域重载后再导出，避免用旧类型写配置。
        /// </summary>
        private static void QueueExportAfterCsharp(bool csharpChanged)
        {
            bool missingType = AnyTableMissingCsharpType();
            bool wait = csharpChanged ||
                        missingType ||
                        EditorApplication.isCompiling ||
                        SessionState.GetBool(PendingExportSessionKey, false);
            if (wait)
            {
                SessionState.SetBool(PendingExportSessionKey, true);
                if (csharpChanged || missingType)
                    AssetDatabase.Refresh();
                Debug.Log("[UniConfig] 已生成 C#，等待 Unity 编译完成后自动继续导出…");
                return;
            }

            ExportConfigsInternal();
            Debug.Log("[UniConfig] C# 无变化，已直接导出配置。");
        }

        [InitializeOnLoadMethod]
        private static void RegisterExportAfterReload()
        {
            AssemblyReloadEvents.afterAssemblyReload -= OnAfterAssemblyReloadForExport;
            AssemblyReloadEvents.afterAssemblyReload += OnAfterAssemblyReloadForExport;
        }

        private static void OnAfterAssemblyReloadForExport()
        {
            EnumRepair.SchedulePrompt();
            if (!SessionState.GetBool(PendingExportSessionKey, false))
                return;
            SessionState.EraseBool(PendingExportSessionKey);
            try
            {
                EnsureLoaded();
                ExportConfigsInternal();
                Debug.Log("[UniConfig] 编译完成，配置导出已自动继续。");
            }
            catch (EnumRepairDeferredException ex)
            {
                Debug.Log("[UniConfig] " + ex.Message);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("UniConfig", ex.Message, "OK");
            }
        }

        /// <summary>
        /// 导出全部配置到各模块所选导出器对应的单文件。若存在未生成 C# 的表，先生成，编译完成后再导出。
        /// </summary>
        public static void ExportConfigs()
        {
            EnsureLoaded();
            EnsureExportTableNamesUnique();

            if (AnyTableMissingCsharpType())
            {
                GenerateCsharp();
                return;
            }

            ExportConfigsInternal();
        }

        private static void ExportConfigsInternal()
        {
            EnsureLoaded();
            EnumRepair.EnsureResolvedForExport();
            EnsureExportTableNamesUnique();

            Dictionary<string, List<ExportTableData>> groups = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, ConfigModule> kv in _modules)
            {
                ConfigModule module = kv.Value;
                if (module?.tables == null) continue;

                string exporterName = ResolveExporterTypeFullName(module.exporterTypeFullName);
                if (!_configExporters.TryGetValue(exporterName, out IConfigExporter exporter))
                    throw new InvalidOperationException($"模块 {module.moduleName} 未配置有效导出器");

                if (!groups.TryGetValue(exporterName, out List<ExportTableData> list))
                {
                    list = new List<ExportTableData>();
                    groups[exporterName] = list;
                }

                foreach (ConfigTable table in module.tables)
                {
                    if (table == null) continue;
                    EnsureTableDataLoaded(table);
                    list.Add(BuildExportTableData(table));
                }
            }

            foreach (KeyValuePair<string, List<ExportTableData>> group in groups)
            {
                if (group.Value == null || group.Value.Count == 0)
                    continue;
                IConfigExporter exporter = _configExporters[group.Key];
                exporter.Export(group.Value);
            }
        }

        private static bool AnyTableMissingCsharpType()
        {
            foreach (ConfigModule module in _modules.Values)
            {
                if (module?.tables == null) continue;
                foreach (ConfigTable table in module.tables)
                {
                    if (table == null) continue;
                    if (table.fields == null || table.fields.Count == 0)
                        continue;

                    if (table.tableId <= 0)
                        return true;

                    string typeName = table.mapCsharpTypeFullName;
                    if (string.IsNullOrEmpty(typeName))
                        typeName = BuildTypeFullName(table);
                    if (FindType(typeName) == null)
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 导出按 tableId 区分表；表名仍需全局唯一（C# 类名约定）。
        /// </summary>
        private static void EnsureExportTableNamesUnique()
        {
            Dictionary<string, string> nameOwner = new(StringComparer.Ordinal);
            Dictionary<int, string> idOwner = new();
            foreach (KeyValuePair<string, ConfigModule> kv in _modules)
            {
                ConfigModule module = kv.Value;
                if (module?.tables == null) continue;
                foreach (ConfigTable table in module.tables)
                {
                    if (table == null || string.IsNullOrEmpty(table.tableName)) continue;
                    if (nameOwner.TryGetValue(table.tableName, out string existingModule))
                        throw new InvalidOperationException(
                            $"导出表名冲突: 「{table.tableName}」同时存在于模块 {existingModule} 与 {kv.Key}。" +
                            "表名必须全局唯一。");

                    nameOwner[table.tableName] = kv.Key;

                    if (table.tableId <= 0) continue;
                    if (idOwner.TryGetValue(table.tableId, out string idModule))
                        throw new InvalidOperationException(
                            $"导出 tableId 冲突: {table.tableId}（{idModule} 与 {kv.Key}/{table.tableName}）。");

                    idOwner[table.tableId] = $"{kv.Key}/{table.tableName}";
                }
            }
        }

        public static ExportTableData BuildExportTableData(ConfigTable table)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));
            EnsureTableDataLoaded(table);
            if (table.misc)
                return BuildMiscExportTableData(table);

            EnsureAutoRowId(table);
            if (table.fields == null || table.fields.Count == 0)
                throw new InvalidOperationException($"表 {table.moduleName}/{table.tableName} 没有字段");

            Type type = ResolveConfigType(table);
            ConstructorInfo ctor = FindAllArgsConstructor(type, table);
            List<object> objects = new(table.items?.Count ?? 0);

            if (table.items != null)
                for (int row = 0; row < table.items.Count; row++)
                {
                    ConfigItem item = table.items[row];
                    if (item == null || item.IsEmpty(table.fields))
                        continue;

                    object[] args = new object[table.fields.Count];
                    for (int i = 0; i < table.fields.Count; i++)
                    {
                        ConfigField field = table.fields[i];
                        string raw = item.GetValue(field.name);
                        try
                        {
                            args[i] = FieldUtils.ToValue(raw, field);
                        }
                        catch (Exception ex)
                        {
                            throw new FormatException(
                                $"导出失败 {table.moduleName}/{table.tableName} 第 {row + 1} 行字段 {field.name}: {ex.Message}",
                                ex);
                        }
                    }

                    objects.Add(ctor.Invoke(args));
                }

            if (table.tableId <= 0)
                throw new InvalidOperationException(
                    $"表 {table.moduleName}/{table.tableName} 尚未分配 tableId，请先执行「生成 C#」。");

            return PackExport(table, type, objects);
        }

        private static ExportTableData BuildMiscExportTableData(ConfigTable table)
        {
            MiscTableSchema.EnsureColumns(table);
            if (table.fields == null || table.fields.Count == 0)
                throw new InvalidOperationException($"表 {table.moduleName}/{table.tableName} 没有字段");
            if (table.tableId <= 0)
                throw new InvalidOperationException(
                    $"表 {table.moduleName}/{table.tableName} 尚未分配 tableId，请先执行「生成 C#」。");

            List<MiscTableSchema.MiscEntry> entries = MiscTableSchema.Collect(table);
            Type type = ResolveConfigType(table);
            Type[] paramTypes = new Type[entries.Count];
            object[] args = new object[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                paramTypes[i] = GetClrType(entries[i].Field);
                args[i] = FieldUtils.ToValue(entries[i].RawValue, entries[i].Field);
            }

            ConstructorInfo ctor = type.GetConstructor(paramTypes);
            if (ctor == null)
                throw new InvalidOperationException(
                    $"类型 {type.FullName} 缺少与杂项字段匹配的构造函数，请重新生成 C#");

            object obj = ctor.Invoke(args);
            return PackExport(table, type, new List<object> { obj });
        }

        /// <summary>
        /// 普通表和杂项表共用。整表数组时杂项表的数组长度是 1。
        /// </summary>
        private static ExportTableData PackExport(ConfigTable table, Type type, List<object> objects)
        {
            EnsureMemoryPackUnityFormatters();
            if (UniConfigEditorSettings.instance.UseArraySerialize)
            {
                Array array = Array.CreateInstance(type, objects.Count);
                for (int i = 0; i < objects.Count; i++)
                    array.SetValue(objects[i], i);
                byte[] payload = MemoryPackSerializer.Serialize(type.MakeArrayType(), array);
                return new ExportTableData(table.moduleName, table.tableName, table.tableId, type, objects,
                    payload, ExportBlobKind.Array);
            }

            return new ExportTableData(table.moduleName, table.tableName, table.tableId, type, objects);
        }

        private static void ApplyLoadedTableData(string moduleName, string tableName, ConfigTable loaded,
            Exception error)
        {
            ConfigModule module = GetModule(moduleName);
            ConfigTable live = module?.FindTable(tableName);
            if (live == null)
                return;

            live.isLoading = false;
            if (error != null)
            {
                Debug.LogError($"[UniConfig] 加载表失败 {moduleName}/{tableName}: {error.Message}");
                return;
            }

            if (loaded != null)
            {
                live.fields = loaded.fields ?? new List<ConfigField>();
                live.items = loaded.items ?? new List<ConfigItem>();
                live.constraints = loaded.constraints ?? new List<FieldConstraint>();
                if (!string.IsNullOrEmpty(loaded.mapCsharpTypeFullName))
                    live.mapCsharpTypeFullName = loaded.mapCsharpTypeFullName;
                if (loaded.tableId > 0)
                    live.tableId = loaded.tableId;
            }
            else
            {
                live.items ??= new List<ConfigItem>();
                live.items.Clear();
            }

            if (live.misc)
                MiscTableSchema.EnsureColumns(live);

            RemoveEmptyItems(live);
            live.cachedRowCount = live.items.Count;
            live.dataLoaded = true;
            live.MarkFkValidationDirty();
            ConstraintEvaluator.EnsureForeignKeyState(live);
        }

        private static ConfigModule LoadModuleFromDisk(string moduleName)
        {
            ModuleMetaSerializer.ModuleMetaDto meta = ModuleMetaSerializer.Load(moduleName);
            ConfigModule module = new()
            {
                moduleName = moduleName,
                exporterTypeFullName = meta?.exporterTypeFullName
            };

            if (meta?.tables != null && meta.tables.Count > 0)
            {
                foreach (ModuleMetaSerializer.TableMetaDto tableMeta in meta.tables)
                {
                    ConfigTable table = CreateTableStub(moduleName, tableMeta);
                    module.tables.Add(table);
                }
            }
            else
            {
                foreach (string tableName in ConfigPaths.DiscoverTableNames(moduleName))
                {
                    ModuleMetaSerializer.TableMetaDto stubMeta = new() { tableName = tableName };
                    ConfigTable table = CreateTableStub(moduleName, stubMeta);
                    module.tables.Add(table);
                }

                SaveModule(module);
            }

            module.exporterTypeFullName = ResolveExporterTypeFullName(module.exporterTypeFullName);
            return module;
        }

        private static string ResolveExporterTypeFullName(string exporterTypeFullName)
        {
            if (!string.IsNullOrEmpty(exporterTypeFullName) &&
                _configExporters.ContainsKey(exporterTypeFullName))
                return exporterTypeFullName;

            string streaming = typeof(StreamingAssetsExporter).FullName;
            if (_configExporters.ContainsKey(streaming))
                return streaming;

            string resources = typeof(ResourcesExporter).FullName;
            if (_configExporters.ContainsKey(resources))
                return resources;

            foreach (string key in _configExporters.Keys)
                return key;

            return streaming;
        }

        private static ConfigTable CreateTableStub(string moduleName, ModuleMetaSerializer.TableMetaDto tableMeta)
        {
            ConfigTable table = new()
            {
                moduleName = moduleName,
                tableName = tableMeta.tableName,
                mapCsharpTypeFullName = tableMeta.mapCsharpTypeFullName ?? string.Empty,
                tableId = tableMeta.tableId,
                cachedRowCount = tableMeta.rowCount,
                dataLoaded = false,
                isLoading = false,
                misc = tableMeta.misc
            };

            if (tableMeta.fields != null)
                foreach (ModuleMetaSerializer.FieldMetaDto field in tableMeta.fields)
                    table.fields.Add(new ConfigField(field.name, (SupportableFieldType)field.type,
                        field.enumTypeFullName, field.remark));

            if (table.fields.Count == 0)
                ConfigRawStorage.LoadTableHeader(moduleName, table.tableName, table);

            if (table.misc)
                MiscTableSchema.EnsureColumns(table);

            return table;
        }

        private static ConfigModule RequireModule(string moduleName)
        {
            if (!_modules.TryGetValue(moduleName, out ConfigModule module))
                throw new InvalidOperationException($"模块不存在: {moduleName}");
            return module;
        }

        private static void ValidateIdentifier(string name, string label)
        {
            if (!FieldUtils.IsValidIdentifier(name))
                throw new InvalidOperationException($"{label}不是合法标识符: {name}");
        }

        private static string BuildTypeFullName(ConfigTable table)
        {
            string ns = UniConfigEditorSettings.instance.rootNamespace;
            if (table != null && table.misc)
                return CsharpConfigFileGenerator.GetMiscTypeFullName(ns, table.tableName);
            return $"{ns}.{CsharpConfigFileGenerator.GetClassName(table.tableName)}";
        }

        private static Type ResolveConfigType(ConfigTable table)
        {
            string typeName = table.mapCsharpTypeFullName;
            if (string.IsNullOrEmpty(typeName))
                typeName = BuildTypeFullName(table);

            Type type = FindType(typeName);
            if (type == null)
                throw new InvalidOperationException(
                    $"找不到配置类型 {typeName}。请先执行「生成 C#」并等待 Unity 编译完成后再导出。");
            return type;
        }

        private static Type FindType(string fullName)
        {
            Type type = Type.GetType(fullName);
            if (type != null) return type;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic) continue;
                string name;
                try
                {
                    name = assembly.GetName().Name;
                }
                catch
                {
                    continue;
                }

                if (string.IsNullOrEmpty(name)) continue;
                if (name.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("UnityEditor", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Unity.", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("System", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "mscorlib", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "netstandard", StringComparison.OrdinalIgnoreCase))
                    continue;

                type = assembly.GetType(fullName);
                if (type != null) return type;
            }

            return null;
        }

        private static ConstructorInfo FindAllArgsConstructor(Type type, ConfigTable table)
        {
            Type[] paramTypes = new Type[table.fields.Count];
            for (int i = 0; i < table.fields.Count; i++)
                paramTypes[i] = GetClrType(table.fields[i]);

            ConstructorInfo ctor = type.GetConstructor(paramTypes);
            if (ctor == null)
                throw new InvalidOperationException(
                    $"类型 {type.FullName} 缺少与表字段匹配的全参构造函数");
            return ctor;
        }

        private static bool _unityFormattersReady;
        private static bool _unityFormattersWarned;

        /// <summary>
        /// 编辑器导出不会跑 RuntimeInitializeOnLoad，曲线格式化器要在序列化前主动注册。
        /// </summary>
        private static void EnsureMemoryPackUnityFormatters()
        {
            UniConfig.Extensions.RangeMemoryPack.RegisterFormatters();
            if (_unityFormattersReady)
                return;

            // 官方源码命名空间是 MemoryPack，不是程序集名 MemoryPack.Unity。
            // https://github.com/Cysharp/MemoryPack/blob/1.21.4/src/MemoryPack.Unity/Assets/MemoryPack.Unity/Runtime/ProviderInitializer.cs
            const string typeName = "MemoryPack.MemoryPackUnityFormatterProviderInitializer";
            Type type = Type.GetType(typeName + ", MemoryPack.Unity") ?? FindType(typeName);
            if (type == null)
            {
                try
                {
                    Assembly assembly = Assembly.Load("MemoryPack.Unity");
                    type = assembly?.GetType(typeName);
                }
                catch (Exception)
                {
                    type = null;
                }
            }

            type ??= FindFormatterInitializer();
            MethodInfo method = type?.GetMethod(
                "RegisterInitialFormatters",
                BindingFlags.Static | BindingFlags.Public);
            if (method == null)
            {
                WarnUnityFormattersOnce("未找到 MemoryPack.Unity 的格式化器注册方法，AnimationCurve 导出会失败。");
                return;
            }

            try
            {
                method.Invoke(null, null);
                _unityFormattersReady = true;
            }
            catch (Exception ex)
            {
                WarnUnityFormattersOnce("注册 MemoryPack.Unity 格式化器失败: " + ex.Message);
            }
        }

        private static Type FindFormatterInitializer()
        {
            const string typeName = "MemoryPackUnityFormatterProviderInitializer";
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type[] types;
                try
                {
                    types = assemblies[i].GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }
                catch (Exception)
                {
                    continue;
                }

                if (types == null)
                    continue;
                for (int t = 0; t < types.Length; t++)
                {
                    if (types[t] != null && types[t].Name == typeName)
                        return types[t];
                }
            }

            return null;
        }

        private static void WarnUnityFormattersOnce(string message)
        {
            if (_unityFormattersWarned)
                return;
            _unityFormattersWarned = true;
            Debug.LogWarning("[UniConfig] " + message);
        }

        private static Type GetClrType(ConfigField field)
        {
            if (field == null) throw new ArgumentNullException(nameof(field));
            if (field.type == SupportableFieldType.Enum)
                return EnumTypeUtil.ResolveOrThrow(field.enumTypeFullName);
            return GetClrType(field.type);
        }

        private static Type GetClrType(SupportableFieldType fieldType)
        {
            return fieldType switch
            {
                SupportableFieldType.Int16 => typeof(short),
                SupportableFieldType.Int32 => typeof(int),
                SupportableFieldType.Int64 => typeof(long),
                SupportableFieldType.UInt16 => typeof(ushort),
                SupportableFieldType.UInt32 => typeof(uint),
                SupportableFieldType.UInt64 => typeof(ulong),
                SupportableFieldType.Single => typeof(float),
                SupportableFieldType.Double => typeof(double),
                SupportableFieldType.Boolean => typeof(bool),
                SupportableFieldType.String => typeof(string),
                SupportableFieldType.Array1D_Int16 => typeof(short[]),
                SupportableFieldType.Array1D_Int32 => typeof(int[]),
                SupportableFieldType.Array1D_Int64 => typeof(long[]),
                SupportableFieldType.Array1D_UInt16 => typeof(ushort[]),
                SupportableFieldType.Array1D_UInt32 => typeof(uint[]),
                SupportableFieldType.Array1D_UInt64 => typeof(ulong[]),
                SupportableFieldType.Array1D_Boolean => typeof(bool[]),
                SupportableFieldType.Array1D_Single => typeof(float[]),
                SupportableFieldType.Array1D_Double => typeof(double[]),
                SupportableFieldType.Array2D_Int16 => typeof(short[][]),
                SupportableFieldType.Array2D_Int32 => typeof(int[][]),
                SupportableFieldType.Array2D_Int64 => typeof(long[][]),
                SupportableFieldType.Array2D_UInt16 => typeof(ushort[][]),
                SupportableFieldType.Array2D_UInt32 => typeof(uint[][]),
                SupportableFieldType.Array2D_UInt64 => typeof(ulong[][]),
                SupportableFieldType.Array2D_Boolean => typeof(bool[][]),
                SupportableFieldType.Array2D_Single => typeof(float[][]),
                SupportableFieldType.Array2D_Double => typeof(double[][]),
                SupportableFieldType.Vector2 => typeof(UnityEngine.Vector2),
                SupportableFieldType.Vector3 => typeof(UnityEngine.Vector3),
                SupportableFieldType.Vector4 => typeof(UnityEngine.Vector4),
                SupportableFieldType.Quaternion => typeof(UnityEngine.Quaternion),
                SupportableFieldType.Vector2Int => typeof(UnityEngine.Vector2Int),
                SupportableFieldType.Vector3Int => typeof(UnityEngine.Vector3Int),
                SupportableFieldType.Color => typeof(UnityEngine.Color),
                SupportableFieldType.Color32 => typeof(UnityEngine.Color32),
                SupportableFieldType.AnimationCurve => typeof(AnimationCurve),
                SupportableFieldType.Range => typeof(UniConfig.Extensions.Range),
                SupportableFieldType.Array1D_String => typeof(string[]),
                _ => throw new ArgumentOutOfRangeException(nameof(fieldType), fieldType, null)
            };
        }

        /// <summary>按全局唯一表名查找。找不到返回 null。</summary>
        public static ConfigTable FindTable(string tableName)
        {
            if (string.IsNullOrEmpty(tableName))
                return null;
            EnsureLoaded();
            foreach (ConfigModule module in _modules.Values)
            {
                ConfigTable table = module?.FindTable(tableName);
                if (table != null)
                    return table;
            }

            return null;
        }

        public static ConfigTable RequireTable(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                throw new ArgumentException("表名不能为空", nameof(tableName));
            ConfigTable table = FindTable(tableName.Trim());
            if (table == null)
                throw new InvalidOperationException($"表不存在: {tableName}");
            EnsureTableDataLoaded(table);
            if (!table.dataLoaded)
                throw new InvalidOperationException($"表 {table.moduleName}/{table.tableName} 数据未能加载");
            return table;
        }

        public static ConfigField AddField(
            string tableName,
            string fieldName,
            string typeName,
            string enumTypeFullName,
            string remark)
        {
            ConfigTable table = RequireMutableTable(tableName);
            ValidateIdentifier(fieldName, "字段名");
            if (table.GetFieldIndex(fieldName) >= 0)
                throw new InvalidOperationException($"字段已存在: {table.tableName}.{fieldName}");

            ConfigField field = new(fieldName, ParseFieldType(typeName, enumTypeFullName, out string enumName), enumName,
                remark);
            table.fields.Add(field);
            string defaultValue = FieldUtils.GetDefaultCellString(field);
            if (table.items != null)
            {
                foreach (ConfigItem item in table.items)
                    item?.SetValue(fieldName, defaultValue);
            }

            SaveTable(table);
            return field;
        }

        public static ConfigField UpdateField(
            string tableName,
            string fieldName,
            string newName,
            string typeName,
            string enumTypeFullName,
            string remark,
            bool updateRemark)
        {
            ConfigTable table = RequireMutableTable(tableName);
            int index = table.GetFieldIndex(fieldName);
            if (index < 0)
                throw new InvalidOperationException($"字段不存在: {table.tableName}.{fieldName}");
            if (UniConfigEditorSettings.instance.IsAutoRowIdField(fieldName))
                throw new InvalidOperationException("id 列由自动行号管理，不能修改");

            ConfigField field = table.fields[index];
            if (!string.IsNullOrEmpty(newName) &&
                !string.Equals(newName, fieldName, StringComparison.Ordinal))
            {
                ValidateIdentifier(newName, "字段名");
                if (table.GetFieldIndex(newName) >= 0)
                    throw new InvalidOperationException($"字段已存在: {table.tableName}.{newName}");
                if (table.items != null)
                {
                    foreach (ConfigItem item in table.items)
                    {
                        if (item == null) continue;
                        string value = item.GetValue(fieldName);
                        item.fieldData.Remove(fieldName);
                        item.SetValue(newName, value);
                    }
                }

                ConstraintEvaluator.RetargetFieldName(table, fieldName, newName);
                UniConfigEditorSettings.instance.RenameColumnWidthField(
                    table.moduleName, table.tableName, fieldName, newName);
                field.name = newName;
            }

            if (!string.IsNullOrEmpty(typeName))
            {
                SupportableFieldType nextType = ParseFieldType(typeName, enumTypeFullName, out string enumName);
                bool typeChanged = field.type != nextType ||
                                   !string.Equals(field.enumTypeFullName ?? string.Empty, enumName,
                                       StringComparison.Ordinal);
                if (typeChanged)
                {
                    field.type = nextType;
                    field.enumTypeFullName = enumName;
                    string cellDefault = FieldUtils.GetDefaultCellString(field);
                    if (table.items != null)
                    {
                        for (int r = 0; r < table.items.Count; r++)
                            table.items[r]?.SetValue(field.name, cellDefault);
                    }

                    ConstraintEvaluator.RemoveConstraintsOnField(table, field.name);
                    table.MarkFkValidationDirty();
                }
            }

            if (updateRemark)
                field.remark = remark ?? string.Empty;

            SaveTable(table);
            return field;
        }

        public static void DeleteField(string tableName, string fieldName)
        {
            ConfigTable table = RequireMutableTable(tableName);
            int index = table.GetFieldIndex(fieldName);
            if (index < 0)
                throw new InvalidOperationException($"字段不存在: {table.tableName}.{fieldName}");
            if (UniConfigEditorSettings.instance.IsAutoRowIdField(fieldName))
                throw new InvalidOperationException("id 列由自动行号管理，不能删除");

            table.fields.RemoveAt(index);
            if (table.items != null)
            {
                foreach (ConfigItem item in table.items)
                    item?.fieldData.Remove(fieldName);
            }

            ConstraintEvaluator.RemoveConstraintsOnField(table, fieldName);
            UniConfigEditorSettings.instance.RemoveColumnWidth(table.moduleName, table.tableName, fieldName);
            SaveTable(table);
        }

        public static int AddRow(string tableName, IReadOnlyDictionary<string, string> values)
        {
            ConfigTable table = RequireTable(tableName);
            if (table.fields == null || table.fields.Count == 0)
                throw new InvalidOperationException($"表 {table.moduleName}/{table.tableName} 没有字段，不能追加数据");
            if (values == null)
                throw new ArgumentNullException(nameof(values));

            ConfigItem item = BuildRow(table, values);
            table.items ??= new List<ConfigItem>();
            table.items.Add(item);
            EnsureAutoRowId(table);
            ConstraintEvaluator.RecalculateRowFormulas(table, table.items.Count - 1);
            table.cachedRowCount = table.items.Count;
            table.MarkFkValidationDirty();
            SaveTable(table);
            return table.items.Count;
        }

        public static void UpdateRow(string tableName, int rowNumber, IReadOnlyDictionary<string, string> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (rowNumber <= 0)
                throw new ArgumentOutOfRangeException(nameof(rowNumber), "行号从 1 开始");

            ConfigTable table = RequireTable(tableName);
            if (table.items == null || (uint)(rowNumber - 1) >= (uint)table.items.Count)
                throw new ArgumentOutOfRangeException(nameof(rowNumber),
                    $"表 {table.moduleName}/{table.tableName} 没有第 {rowNumber} 行");

            int index = rowNumber - 1;
            ConfigItem item = table.items[index] ?? new ConfigItem();
            table.items[index] = item;
            EnsureKnownFields(table, values);
            ApplyFieldValues(table, item, values, false);
            EnsureAutoRowId(table);
            ConstraintEvaluator.RecalculateRowFormulas(table, index);
            table.MarkFkValidationDirty();
            SaveTable(table);
        }

        public static void DeleteRow(string tableName, int rowNumber)
        {
            ConfigTable table = RequireTable(tableName);
            if (rowNumber <= 0 || table.items == null || rowNumber > table.items.Count)
                throw new ArgumentOutOfRangeException(nameof(rowNumber),
                    $"表 {table.moduleName}/{table.tableName} 没有第 {rowNumber} 行");

            table.items.RemoveAt(rowNumber - 1);
            table.cachedRowCount = table.items.Count;
            EnsureAutoRowId(table);
            table.MarkFkValidationDirty();
            SaveTable(table);
        }

        private static ConfigTable RequireMutableTable(string tableName)
        {
            ConfigTable table = RequireTable(tableName);
            if (table.misc)
                throw new InvalidOperationException($"杂项表 {table.tableName} 的列是固定的，不能增删改字段");
            return table;
        }

        private static SupportableFieldType ParseFieldType(
            string typeName,
            string enumTypeFullName,
            out string resolvedEnumName)
        {
            resolvedEnumName = string.Empty;
            if (string.IsNullOrWhiteSpace(typeName))
                throw new ArgumentException("字段类型不能为空", nameof(typeName));

            string token = typeName.Trim();
            SupportableFieldType type;
            if (string.Equals(token, "enum", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(token, "Enum", StringComparison.Ordinal))
            {
                type = SupportableFieldType.Enum;
            }
            else
            {
                int displayIndex = Array.IndexOf(FieldUtils.DISPLAY_NAMES, token);
                if (displayIndex >= 0 && displayIndex != (int)SupportableFieldType.Enum)
                    type = (SupportableFieldType)displayIndex;
                else if (!Enum.TryParse(token, false, out type) ||
                         type == SupportableFieldType.Enum ||
                         !Enum.IsDefined(typeof(SupportableFieldType), type))
                    throw new InvalidOperationException($"无法识别字段类型: {typeName}");
            }

            if (type != SupportableFieldType.Enum)
                return type;

            if (string.IsNullOrWhiteSpace(enumTypeFullName))
                throw new InvalidOperationException("枚举字段需要 enumTypeFullName");
            resolvedEnumName = enumTypeFullName.Trim();
            EnumTypeUtil.ResolveOrThrow(resolvedEnumName);
            return SupportableFieldType.Enum;
        }

        private static ConfigItem BuildRow(ConfigTable table, IReadOnlyDictionary<string, string> values)
        {
            EnsureKnownFields(table, values);
            ConfigItem item = new();
            ApplyFieldValues(table, item, values, true);
            return item;
        }

        private static void EnsureKnownFields(ConfigTable table, IReadOnlyDictionary<string, string> values)
        {
            foreach (string key in values.Keys)
            {
                if (string.IsNullOrEmpty(key) || table.GetFieldIndex(key) < 0)
                    throw new InvalidOperationException(
                        $"表 {table.moduleName}/{table.tableName} 不存在字段 {key}，不能新增字段");
            }
        }

        private static void ApplyFieldValues(
            ConfigTable table,
            ConfigItem item,
            IReadOnlyDictionary<string, string> values,
            bool fillMissing)
        {
            for (int i = 0; i < table.fields.Count; i++)
            {
                ConfigField field = table.fields[i];
                if (field == null || string.IsNullOrEmpty(field.name))
                    continue;
                if (UniConfigEditorSettings.instance.IsAutoRowIdField(field.name))
                    continue;
                if (ConstraintEvaluator.IsFormulaField(table, field.name))
                    continue;

                bool provided = values.TryGetValue(field.name, out string given);
                if (!provided && !fillMissing)
                    continue;

                string raw = provided && given != null
                    ? given
                    : fillMissing
                        ? FieldUtils.GetDefaultCellString(field)
                        : string.Empty;
                FieldUtils.ToValue(raw, field);
                if (ConstraintEvaluator.TryGetRange(table, field, out double min, out double max) &&
                    (ConstraintEvaluator.TryParseScalar(raw, out double number) ||
                     string.IsNullOrWhiteSpace(raw)))
                {
                    if (string.IsNullOrWhiteSpace(raw))
                        number = 0d;
                    double clamped = ConstraintEvaluator.ClampScalar(number, min, max, field.type);
                    raw = ConstraintEvaluator.FormatScalar(clamped, field.type);
                }

                item.SetValue(field.name, raw);
            }
        }
    }
}