#region

using System.Collections.Generic;

#endregion

namespace UniConfig.Editor
{
    public enum UniConfigLanguage
    {
        Chinese = 0,
        English = 1
    }

    /// <summary>
    /// UniConfig 编辑器界面本地化（中文 / English）。
    /// </summary>
    public static class UniConfigLoc
    {
        private static readonly Dictionary<string, string[]> Table = new()
        {
            // 顶部工具栏
            ["load"] = new[] { "加载", "Load" },
            ["load.tip"] = new[] { "重新加载 Config 目录", "Reload Config folder" },
            ["save"] = new[] { "保存", "Save" },
            ["save_all.tip"] = new[] { "保存全部模块/表", "Save all modules/tables" },
            ["gen_cs"] = new[] { "生成C#", "Gen C#" },
            ["gen_cs.tip"] = new[]
                { "生成 Cfg.g.cs，完成后自动导出配置", "Generate Cfg.g.cs, then export configs" },
            ["export"] = new[] { "导出配置", "Export" },
            ["export.tip"] = new[]
                { "按各模块导出器写出 configs.bytes（缺 C# 时会先生成）", "Write configs.bytes per exporter (auto Gen C# if needed)" },
            ["auto_save"] = new[] { "自动保存", "Auto Save" },
            ["auto_save.tip"] = new[] { "关闭窗口时自动保存一次", "Auto-save when closing the window" },
            ["settings"] = new[] { "设置", "Settings" },
            ["settings.tip"] = new[] { "打开 UniConfig 设置", "Open UniConfig settings" },
            ["unsaved"] = new[] { "*未保存", "*Unsaved" },
            ["language"] = new[] { "语言", "Language" },
            ["settings.enums"] = new[] { "自定义枚举类型", "Custom Enum Types" },
            ["settings.enums_hint"] = new[]
            {
                "使用下方列表添加枚举的完整类型名（含命名空间）。保存后会出现在配置表字段类型下拉中；单元格用下拉选择成员；默认值为底层数值最小的成员。重复项会自动去除。",
                "Use the list below to add fully-qualified enum type names. They appear in the field-type dropdown; cells use a member popup; default is the smallest underlying value. Duplicates are removed automatically."
            },
            ["settings.enums_add"] = new[] { "添加", "Add" },
            ["settings.enums_dup"] = new[] { "该枚举类型已添加", "This enum type is already added" },
            ["settings.enums_invalid"] = new[]
            {
                "无法添加枚举「{0}」：{1}\n请确认脚本已编译且类型为 enum。",
                "Cannot add enum \"{0}\": {1}\nEnsure scripts compiled and the type is an enum."
            },
            ["enum_repair.title"] = new[] { "修复枚举数据", "Repair Enum Data" },
            ["enum_repair.help"] = new[]
            {
                "自定义枚举的成员发生了变化（改名、删除，或相同名称的顺序/数值变了），或者单元格里还有无法解析的旧值。请把每一项旧数据指定到新的枚举成员。默认按同名对应；如果是整体调换了顺序，可用「按原顺序对应」。",
                "Custom enum members changed (rename, delete, or same names with a new order or value), or some cells still hold values that no longer parse. Map each old entry to a new member. Same-name matching is the default; use match-by-order if the whole list was reordered."
            },
            ["enum_repair.old_value"] = new[] { "旧值", "Old Value" },
            ["enum_repair.old_name"] = new[] { "旧名称", "Old Name" },
            ["enum_repair.status"] = new[] { "变化", "Change" },
            ["enum_repair.new_member"] = new[] { "修复为", "Map To" },
            ["enum_repair.by_name"] = new[] { "按名称对应", "Match by Name" },
            ["enum_repair.by_order"] = new[] { "按原顺序对应", "Match by Order" },
            ["enum_repair.status_same"] = new[] { "未变化", "Unchanged" },
            ["enum_repair.status_value"] = new[] { "顺序或数值已变", "Order or value changed" },
            ["enum_repair.status_missing"] = new[] { "已删除或改名", "Renamed or removed" },
            ["enum_repair.status_cell"] = new[] { "无法解析", "Unparsed cell" },
            ["enum_repair.apply"] = new[] { "应用修复", "Apply Repair" },
            ["enum_repair.later"] = new[] { "稍后处理", "Later" },
            ["enum_repair.no_members"] = new[]
                { "该枚举当前没有成员，无法修复。", "This enum has no members, so it cannot be repaired." },
            ["enum_repair.done"] = new[]
            {
                "枚举修复完成：{0} 个类型，改写 {1} 处单元格。",
                "Enum repair finished: {0} type(s), {1} cell(s) rewritten."
            },
            ["enum_repair.export_blocked"] = new[]
                { "已取消导出：枚举数据还没有修复。", "Export cancelled: enum data has not been repaired." },
            ["enum_repair.none_value"] = new[] { "—", "—" },
            ["enum_repair.scanning"] = new[] { "正在检查枚举数据", "Checking enum data" },
            ["enum_repair.applying"] = new[] { "正在写回枚举数据", "Rewriting enum data" },
            ["numeric.overflow"] = new[]
                { "计算溢出，结果超出 {0} 的范围", "Overflow: result is outside the range of {0}" },
            ["numeric.invalid"] = new[] { "无法计算该表达式", "Cannot evaluate this expression" },
            ["type_cat.scalar"] = new[] { "基础", "Scalar" },
            ["type_cat.array1d"] = new[] { "一维数组", "Array 1D" },
            ["type_cat.array2d"] = new[] { "二维数组", "Array 2D" },
            ["type_cat.unity"] = new[] { "Unity", "Unity" },
            ["type_cat.enum"] = new[] { "枚举", "Enum" },
            ["type_cat.extension"] = new[] { "扩展类型", "Extension" },

            // 模块工具栏
            ["new_module"] = new[] { "新建", "New" },
            ["new_module.tip"] = new[] { "新建模块", "Create module" },
            ["add_table"] = new[] { "加表", "Add Table" },
            ["add_table.tip"] = new[] { "在当前模块下新建表", "Create table in current module" },
            ["add_misc_table"] = new[] { "加杂项表", "Add Misc" },
            ["add_misc_table.tip"] = new[]
            {
                "新建列固定为 name / type / value / 备注 的杂项表",
                "Create a misc table locked to name / type / value / remark"
            },
            ["remark"] = new[] { "备注", "Remark" },
            ["remark.open"] = new[] { "字段备注", "Field Notes" },
            ["remark.open.tip"] = new[]
            {
                "编辑各字段备注。空文本不会导出 XML 文档注释",
                "Edit field notes. Empty text is not exported as XML docs"
            },
            ["remark.none"] = new[] { "（无备注）", "(No remark)" },
            ["misc_table"] = new[] { "杂项", "Misc" },
            ["misc_type_invalid"] = new[] { "类型无效", "Invalid type" },
            ["rename"] = new[] { "重命名", "Rename" },
            ["rename_module.tip"] = new[] { "重命名当前模块", "Rename current module" },
            ["delete"] = new[] { "删除", "Delete" },
            ["delete_module.tip"] = new[] { "删除当前模块", "Delete current module" },
            ["exporter"] = new[] { "导出器", "Exporter" },
            ["no_exporter"] = new[] { "(无可用导出器)", "(No exporter)" },

            // 表工具栏
            ["export_type"] = new[] { "导出的类型", "Export type" },
            ["not_exported"] = new[] { "尚未导出", "Not exported" },
            ["rename_table.tip"] = new[] { "重命名当前表", "Rename current table" },
            ["delete_table.tip"] = new[] { "删除当前表", "Delete current table" },
            ["save_table.tip"] = new[] { "保存当前表", "Save current table" },
            ["add_field"] = new[] { "加字段", "Add Field" },
            ["add_field.tip"] = new[] { "添加字段", "Add field" },
            ["field.add"] = new[] { "新增字段", "Add Field" },
            ["field.delete"] = new[] { "删除字段", "Delete Field" },
            ["add_row"] = new[] { "加行", "Add Row" },
            ["add_row.tip"] = new[] { "添加行", "Add row" },
            ["search_cols"] = new[] { "搜索列", "Search Cols" },
            ["visible_cols"] = new[] { "显示列", "Visible Cols" },
            ["header.pin"] = new[] { "固定表头", "Pin Header" },
            ["header.pin.tip"] = new[]
            {
                "表头固定在顶部。关闭后表头随数据一起滚动",
                "Keep the header fixed. Turn off to scroll it with the rows"
            },
            ["delete_row"] = new[] { "删行", "Del Row" },
            ["delete_row.tip"] = new[] { "勾选后每行调序按钮后出现删除按钮", "Show a delete button after the reorder buttons" },
            ["delete_row.confirm"] = new[] { "确认删除第 {0} 行？", "Delete row {0}?" },
            ["delete_col"] = new[] { "删除列", "Del Col" },
            ["delete_col.tip"] = new[] { "删除下拉框中勾选的列", "Delete checked columns" },
            ["type"] = new[] { "类型", "Type" },
            ["move_left"] = new[] { "左移列", "Move left" },
            ["move_right"] = new[] { "右移列", "Move right" },
            ["move_front"] = new[] { "移到最前。有 id 列时排在 id 后面", "Move to front. Stays after id when that column exists" },
            ["move_back"] = new[] { "移到最后", "Move to end" },
            ["no_fields"] = new[] { "(无字段)", "(No fields)" },

            // 分页 / 搜索 / 加载
            ["page_info"] = new[]
                { "共 {0} 行{1}", "Total {0} rows{1}" },
            ["page_size"] = new[] { "每页", "Per page" },
            ["page_index"] = new[] { "第 {0}/{1} 页", "Page {0}/{1}" },
            ["match_count"] = new[] { "（匹配 {0}）", " (matched {0})" },
            ["searching_tag"] = new[] { "（搜索中…）", " (searching…)" },
            ["searching_help"] = new[]
            {
                "正在搜索{0}\n大数据量在后台处理，完成后自动刷新列表。",
                "Searching{0}\nLarge tables are processed in background; the list refreshes when done."
            },
            ["loading_help"] = new[]
            {
                "正在加载表数据：{0}/{1}{2}\n大表会在后台读取，编辑器不会卡死。",
                "Loading table: {0}/{1}{2}\nLarge tables load in background without freezing the editor."
            },
            ["select_hint"] = new[] { "请从左侧选择模块与配置表。", "Select a module and table from the left." },
            ["no_visible_cols"] = new[] { "当前没有可见列，请在「显示列」中勾选。", "No visible columns. Check some in Visible Cols." },

            // 状态栏
            ["ready"] = new[] { "就绪", "Ready" },
            ["module"] = new[] { "模块", "Module" },
            ["table"] = new[] { "表", "Table" },
            ["auto_save_on"] = new[] { "自动保存: 开", "Auto Save: On" },
            ["status.loaded_config"] = new[] { "已加载 Config 目录", "Config folder loaded" },
            ["status.saved_all"] = new[] { "已保存全部模块/表", "All modules/tables saved" },
            ["status.saved_all_skip"] = new[] { "已保存全部模块/表（跳过 {0} 行空数据）", "All saved (skipped {0} empty rows)" },
            ["status.generated"] = new[] { "已生成: {0}", "Generated: {0}" },
            ["status.generated_then_export"] = new[]
                { "已生成 {0}，编译完成后自动导出", "Generated {0}. Export continues after compile" },
            ["status.generated_and_exported"] = new[]
                { "已生成 {0}，并已导出配置", "Generated {0} and exported configs" },
            ["status.exported"] = new[]
                { "已导出配置（若刚生成 C# 将在编译后自动继续）", "Exported (auto-continues after compile if C# was generated)" },
            ["status.exporter_updated"] = new[] { "模块导出器已更新: {0}", "Module exporter updated: {0}" },
            ["status.module_created"] = new[] { "已创建模块: {0}", "Module created: {0}" },
            ["status.table_created"] = new[] { "已创建表: {0}/{1}", "Table created: {0}/{1}" },
            ["status.module_deleted"] = new[] { "模块已删除", "Module deleted" },
            ["status.table_deleted"] = new[] { "表已删除", "Table deleted" },
            ["status.name_empty"] = new[] { "名称不能为空", "Name cannot be empty" },
            ["status.module_renamed"] = new[] { "模块已重命名为 {0}", "Module renamed to {0}" },
            ["status.table_renamed"] = new[] { "表已重命名为 {0}", "Table renamed to {0}" },
            ["status.loading"] = new[] { "正在加载 {0}/{1} ...", "Loading {0}/{1} ..." },
            ["status.loaded"] = new[] { "已加载 {0}/{1}（{2} 行）", "Loaded {0}/{1} ({2} rows)" },
            ["status.load_failed"] = new[] { "加载失败 {0}/{1}", "Load failed {0}/{1}" },
            ["status.saved_table"] = new[] { "已保存 {0}/{1}", "Saved {0}/{1}" },
            ["status.saved_table_skip"] =
                new[] { "已保存 {0}/{1}（跳过 {2} 行空数据）", "Saved {0}/{1} (skipped {2} empty rows)" },
            ["status.row_deleted"] = new[] { "已删除第 {0} 行", "Deleted row {0}" },
            ["status.cols_deleted"] = new[] { "已删除 {0} 列", "Deleted {0} column(s)" },
            ["status.undo"] = new[] { "已撤销：{0}", "Undid: {0}" },
            ["status.redo"] = new[] { "已重做：{0}", "Redid: {0}" },
            ["status.undo_empty"] = new[] { "没有可撤销的操作", "Nothing to undo" },
            ["status.redo_empty"] = new[] { "没有可重做的操作", "Nothing to redo" },
            ["edit.cell"] = new[] { "编辑单元格", "Edit cell" },
            ["edit.delete_row"] = new[] { "删除行", "Delete row" },
            ["edit.delete_column"] = new[] { "删除列", "Delete column" },
            ["edit.delete_table"] = new[] { "删除表", "Delete table" },
            ["edit.delete_module"] = new[] { "删除模块", "Delete module" },
            ["edit.rename"] = new[] { "重命名", "Rename" },
            ["status.searching"] = new[] { "正在搜索 {0}/{1} …", "Searching {0}/{1} …" },
            ["status.search_done"] = new[] { "搜索完成：匹配 {0} / {1} 行", "Search done: {0} / {1} rows matched" },

            // 对话框
            ["ok"] = new[] { "确定", "OK" },
            ["cancel"] = new[] { "取消", "Cancel" },
            ["select_module_first"] = new[] { "请先选择一个模块", "Select a module first" },
            ["delete_module.title"] = new[] { "删除模块", "Delete Module" },
            ["delete_module.msg"] = new[]
                { "确认删除模块「{0}」及其所有表？", "Delete module \"{0}\" and all its tables?" },
            ["delete_table.title"] = new[] { "删除表", "Delete Table" },
            ["delete_table.msg"] = new[]
                { "确认删除表「{0}/{1}」？", "Delete table \"{0}/{1}\"?" },
            ["delete_row.title"] = new[] { "删除行", "Delete Row" },
            ["delete_row.need_index"] = new[] { "请先输入要删除的行号（从 1 开始）。", "Enter a row number first (1-based)." },
            ["delete_row.need_int"] = new[] { "行号必须是整数。", "Row number must be an integer." },
            ["delete_row.empty"] = new[] { "当前表没有数据行。", "The table has no rows." },
            ["delete_row.invalid"] = new[] { "行号无效，请输入 1 ~ {0}。", "Invalid row number. Enter 1 ~ {0}." },
            ["delete_col.title"] = new[] { "删除列", "Delete Column" },
            ["delete_col.need_select"] = new[] { "请先在下拉框中勾选要删除的列。", "Check columns to delete in the dropdown first." },
            ["delete_col.none"] = new[] { "没有可删除的列。", "No columns to delete." },
            ["delete_col.confirm"] = new[] { "确认删除以下 {0} 列？\n{1}", "Delete the following {0} column(s)?\n{1}" },
            ["delete_col.constraints"] = new[]
            {
                "这些字段上的约束也会被删除：{0}",
                "Constraints on these fields will also be deleted: {0}"
            },

            // 设置窗口
            ["settings.code_gen"] = new[] { "代码生成", "Code Generation" },
            ["settings.cs_dir"] = new[] { "Cfg.g.cs 导出目录", "Cfg.g.cs export folder" },
            ["settings.root_ns"] = new[] { "根命名空间", "Root namespace" },
            ["settings.export"] = new[] { "配置导出", "Config Export" },
            ["settings.res_dir"] = new[] { "Resources 导出目录", "Resources export folder" },
            ["settings.sa_dir"] = new[] { "StreamingAssets 导出目录", "StreamingAssets export folder" },
            ["settings.export_file_short"] = new[]
            {
                "导出文件名固定为 configs.bytes。鼠标停在目录和导出方式上可看说明。",
                "Export file name is always configs.bytes. Hover a folder or the export mode for details."
            },
            ["settings.export_file_hint"] = new[]
            {
                "文件名固定为 configs.bytes。Resources 加载时请去掉扩展名（例如目录 Assets/Resources → 加载路径 \"configs\"）。",
                "File name is always configs.bytes. For Resources.Load, omit the extension (e.g. Assets/Resources → load path \"configs\")."
            },
            ["settings.serialize_mode"] = new[] { "导出方式", "Export mode" },
            ["settings.serialize_per_row"] = new[] { "逐行", "Per row" },
            ["settings.serialize_array"] = new[] { "整表数组", "Whole-table array" },
            ["settings.serialize_mode_hint"] = new[]
            {
                "逐行保持原来的文件格式。整表数组把每张表写成一块数组，并在文件头记录最大的一块长度，StreamingAssets 只分配一块这么大的缓冲区反复使用。杂项表同样按这套格式导出，数组里只有一个对象。",
                "Per row keeps the current file format. Whole-table array writes each table as one array and stores the largest block size in the file header, so StreamingAssets allocates a single buffer of that size and reuses it. Misc tables use the same format, and the array contains a single object."
            },
            ["settings.editor"] = new[] { "编辑器", "Editor" },
            ["settings.auto_save_close"] = new[] { "关闭时自动保存", "Auto-save on close" },
            ["settings.hotkey"] = new[] { "启用快捷键", "Enable hotkey" },
            ["settings.hotkey.combo"] = new[] { "快捷键", "Shortcut" },
            ["settings.hotkey.press"] = new[] { "请按下快捷键…", "Press a shortcut…" },
            ["settings.hotkey.hint"] = new[]
            {
                "按下要使用的组合键，Esc 取消。启用后用该快捷键打开或关闭配置编辑器。默认是左 Ctrl + 空格。",
                "Press the shortcut to use. Esc cancels. When enabled, the shortcut opens or closes the config editor. Default is Left Ctrl + Space."
            },
            ["settings.color_tags"] = new[] { "行颜色标记", "Row color tags" },
            ["settings.color_tags_hint"] = new[]
            {
                "这些颜色只在配置编辑器里给行做标记，不会写入导出的配置。表格中可按表单独隐藏颜色列。",
                "These colors only mark rows in the config editor and are not exported. Each table can hide the color column on its own."
            },
            ["settings.color_tag_add"] = new[] { "添加颜色", "Add color" },
            ["color_tag.show"] = new[] { "颜色", "Color" },
            ["color_tag.none"] = new[] { "无", "None" },
            ["row.reorder"] = new[] { "调序", "Reorder" },
            ["row.move_up"] = new[] { "上移此行", "Move row up" },
            ["row.move_down"] = new[] { "下移此行", "Move row down" },
            ["settings.auto_row_id"] = new[] { "自动创建 id 字段", "Auto-create id field" },
            ["settings.auto_row_id_hint"] = new[]
            {
                "每张表会有 int 字段 id，值等于行号（从 1 开始，与 # 列一致），不可编辑。该列默认不在表格中显示，可在「显示列」里打开。每张表的显示列选择会被记住。",
                "Each table gets an int field named id. Its value is the row number (1-based, same as the # column) and cannot be edited. The column is hidden by default; turn it on in Visible Cols. Visible column choices are remembered per table."
            },
            ["delete_col.id_locked"] = new[]
            {
                "id 列由「自动创建 id 字段」管理，不能删除。",
                "The id column is managed by Auto-create id field and cannot be deleted."
            },
            ["settings.open_editor"] = new[] { "打开配置编辑器", "Open Config Editor" },
            ["settings.llm_agent"] = new[] { "开启", "Enable" },
            ["settings.llm_agent_off"] = new[]
            {
                "关闭时不会监听本机端口。",
                "The local port is not opened while this is off."
            },
            ["settings.llm_agent_port"] = new[] { "端口", "Port" },
            ["settings.llm_agent_port_hint"] = new[]
            {
                "0 表示自动从 49152–65535 里选一个空闲端口。",
                "0 picks a free port from 49152-65535."
            },
            ["settings.llm_agent_actual_port"] = new[] { "实际监听端口", "Listening port" },
            ["settings.llm_agent_temp_port"] = new[]
            {
                "首选端口已被占用，当前使用临时端口。",
                "The preferred port is in use. A temporary port is being used."
            },
            ["settings.llm_agent_stopped"] = new[] { "未启动", "Not running" },
            ["settings.llm_agent_delete"] = new[] { "删除前确认", "Confirm before delete" },
            ["settings.llm_agent_ask"] = new[] { "询问", "Ask" },
            ["settings.llm_agent_allow"] = new[] { "不再询问", "Don't ask" },
            ["settings.llm_agent_delete_module"] = new[] { "删除模块", "Delete module" },
            ["settings.llm_agent_delete_table"] = new[] { "删除表", "Delete table" },
            ["settings.llm_agent_delete_field"] = new[] { "删除字段", "Delete field" },
            ["settings.llm_agent_delete_row"] = new[] { "删除行", "Delete row" },
            ["settings.llm_agent_allow_all"] = new[]
            {
                "当前为总是允许删除，不再弹窗。",
                "Deletes are currently always allowed and will not ask."
            },
            ["agent.delete.title"] = new[] { "LLM Agent 请求删除", "LLM Agent delete request" },
            ["agent.delete.confirm"] = new[] { "确认删除", "Delete" },
            ["agent.delete.cancel"] = new[] { "取消", "Cancel" },
            ["agent.delete.allow_all"] = new[] { "总是允许", "Always allow" },
            ["agent.delete.ask_all"] = new[] { "总是询问", "Always ask" },
            ["agent.delete.allow_kind"] = new[] { "此类型删除不再询问", "Don't ask for this delete type" },
            ["agent.delete.ask_kind"] = new[] { "此类型删除时总是询问", "Always ask for this delete type" },
            ["agent.delete.timeout"] = new[]
            {
                "请在 30 秒内确认。超时将拒绝这次删除。剩余 {0} 秒。",
                "Confirm within 30 seconds. The delete is rejected if time runs out. {0} seconds left."
            },

            // 约束
            ["constraint.open"] = new[] { "添加约束", "Constraints" },
            ["constraint.open.tip"] = new[] { "打开字段约束编辑窗口（外键 / 公式 / 范围）", "Open field constraints (FK / formula / range)" },
            ["constraint.table_missing"] = new[] { "表已不存在，请关闭此窗口。", "Table no longer exists. Close this window." },
            ["constraint.need_load"] = new[] { "请先加载表数据后再编辑约束。", "Load table data before editing constraints." },
            ["constraint.load_now"] = new[] { "立即加载", "Load Now" },
            ["constraint.add"] = new[] { "新建约束", "Add" },
            ["constraint.remove"] = new[] { "删除约束", "Remove" },
            ["constraint.validate_fk"] = new[] { "校验外键", "Validate FK" },
            ["constraint.recalc_all"] = new[] { "全部重算", "Recalc All" },
            ["constraint.save"] = new[] { "保存", "Save" },
            ["constraint.formula_hint"] = new[]
            {
                "在表达式中直接书写：本表 {attack}；跨表/跨模块 {Test2Module/Skill.attack}。跨表默认用双方 id 对齐。\n公式字段在表格中不可编辑，依赖字段变化时会自动重算；表达式合法后会自动全表计算一次。",
                "Write directly in the expression: local {attack}; cross {Module/Table.attack}. Cross-table rows match by id.\nFormula fields are read-only in the grid and recalculate when dependencies change; a full apply runs once when the formula becomes valid."
            },
            ["constraint.formula_ok"] = new[] { "表达式合法。", "Expression is valid." },
            ["constraint.save_blocked"] = new[]
                { "存在不合法的约束，已阻止保存。请先修正。", "Invalid constraint(s). Fix them before saving." },
            ["constraint.recalc_warn"] = new[]
                { "已更新 {0} 个单元格，另有 {1} 条警告。", "Updated {0} cell(s), with {1} warning(s)." },
            ["constraint.err_fk_incomplete"] = new[] { "字段 {0} 的外键配置不完整。", "FK config incomplete for field {0}." },
            ["constraint.err_fk_table"] = new[] { "字段 {0}：找不到引用表 {1}/{2}。", "Field {0}: ref table {1}/{2} not found." },
            ["constraint.err_fk_value"] = new[]
                { "第 {0} 行 {1}='{2}' 不在 {3}/{4}.{5} 中。", "Row {0} {1}='{2}' not in {3}/{4}.{5}." },
            ["constraint.err_fk_element"] = new[]
            {
                "第 {0} 行字段 {1} 的元素 '{2}' 不在 {3}/{4}.{5} 中。",
                "Row {0} field {1} element '{2}' is not in {3}/{4}.{5}."
            },
            ["constraint.err_no_target"] = new[] { "未选择目标字段。", "Target field is empty." },
            ["constraint.err_target_missing"] = new[] { "目标字段 {0} 不存在。", "Target field {0} does not exist." },
            ["constraint.err_empty_expr"] = new[] { "字段 {0} 的公式表达式为空。", "Formula for {0} is empty." },
            ["constraint.err_empty_token"] = new[] { "字段 {0} 的公式包含空的 {{}}。", "Formula for {0} contains empty {{}}." },
            ["constraint.err_self_ref"] = new[] { "字段 {0} 的公式不能引用自身。", "Formula for {0} cannot reference itself." },
            ["constraint.err_local_field"] = new[] { "字段 {0}：本表不存在字段 {1}。", "Field {0}: local field {1} not found." },
            ["constraint.err_cross_table"] = new[]
                { "字段 {0}：找不到跨表 {1}/{2}。", "Field {0}: cross table {1}/{2} not found." },
            ["constraint.err_cross_field"] = new[]
                { "字段 {0}：跨表引用 {1} 的字段不存在。", "Field {0}: cross ref {1} field missing." },
            ["constraint.err_expr_parse"] = new[] { "字段 {0} 表达式无法解析：{1}", "Field {0} expression error: {1}" },
            ["constraint.err_row"] = new[] { "第 {0} 行字段 {1}：{2}", "Row {0} field {1}: {2}" },
            ["constraint.list"] = new[] { "约束列表", "Constraints" },
            ["constraint.detail"] = new[] { "约束详情", "Details" },
            ["constraint.empty"] = new[] { "暂无约束，点击「新建约束」添加。", "No constraints yet. Click Add." },
            ["constraint.select_one"] = new[] { "请选择左侧一条约束进行编辑。", "Select a constraint on the left." },
            ["constraint.no_fields"] = new[] { "当前表没有字段。", "This table has no fields." },
            ["constraint.no_modules"] = new[] { "没有可用模块。", "No modules available." },
            ["constraint.no_tables"] = new[] { "该模块下没有表。", "No tables in this module." },
            ["constraint.fk_need_fields"] = new[]
            {
                "引用表暂无字段定义，可手动填写字段名，或先打开该表加载。", "Ref table has no fields yet. Type field name or load that table first."
            },
            ["constraint.target_field"] = new[] { "目标字段", "Target Field" },
            ["constraint.reconfigure"] = new[] { "重新设置", "Reconfigure" },
            ["constraint.drop"] = new[] { "删除约束", "Delete Constraints" },
            ["constraint.type_changed.title"] = new[] { "约束失效", "Constraint Invalid" },
            ["constraint.type_changed.msg"] = new[]
            {
                "字段 {0} 的类型已改变，原有约束已失效，需要重新设置。若不重新设置，将删除该字段的约束。",
                "Field {0} changed type, so its constraints are no longer valid and must be set again. They will be deleted if you do not reconfigure them."
            },
            ["constraint.kind_fk"] = new[] { "外键", "FK" },
            ["constraint.kind_formula"] = new[] { "公式", "Formula" },
            ["constraint.kind_range"] = new[] { "范围", "Range" },
            ["constraint.range_min"] = new[] { "最小值", "Min" },
            ["constraint.range_max"] = new[] { "最大值", "Max" },
            ["constraint.range_hint"] = new[]
            {
                "整数或浮点列可设置闭区间。单元格左侧的 ↔ 按住左右拖可改数值，鼠标移动越快，数值变化越快；右侧仍可直接输入，结果会限制在范围内。",
                "Integer or float columns can use an inclusive range. Drag ↔ on the left of a cell to scrub the value; faster mouse movement changes it faster. The rest of the cell can still be typed, and the result is clamped."
            },
            ["constraint.range_not_numeric"] = new[]
            {
                "范围约束只能用在整数、浮点列，或由它们组成的一维数组上。",
                "Range constraints only apply to integer or float columns, or one-dimensional arrays of those types."
            },
            ["constraint.range_array_hint"] = new[]
            {
                "一维数组的每个元素都要落在这个闭区间里。有元素超出范围时单元格变红，输入内容会保留。",
                "Every element of a one-dimensional array must lie in this inclusive range. A cell turns red when an element is outside it, and the typed text is kept."
            },
            ["constraint.range_array_ok"] = new[]
            {
                "数组里的每个元素都会按这个范围检查。",
                "Each array element is checked against this range."
            },
            ["constraint.range_invalid_status"] = new[]
                { "数组元素超出范围", "Array element is outside the range" },
            ["constraint.range_order"] = new[]
                { "最小值不能大于最大值。", "Min cannot be greater than max." },
            ["constraint.range_readonly"] = new[]
            {
                "该字段当前只读（公式或自动行号），范围拖动不会出现。",
                "This field is read-only (formula or auto row id), so the range drag handle will not appear."
            },
            ["constraint.range_ok"] = new[]
                { "范围内的值可以在表里拖动或输入。", "Values inside the range can be dragged or typed in the grid." },
            ["constraint.err_range_type"] = new[]
            {
                "字段 {0} 不是整数、浮点列或对应的一维数组，不能使用范围约束。",
                "Field {0} is not an integer, float, or matching one-dimensional array, so it cannot use a range constraint."
            },
            ["constraint.err_range_order"] = new[]
                { "字段 {0} 的范围最小值大于最大值。", "Field {0} has min greater than max." },
            ["constraint.fk_module"] = new[] { "引用模块", "Ref Module" },
            ["constraint.fk_table"] = new[] { "引用表", "Ref Table" },
            ["constraint.fk_field"] = new[] { "引用字段", "Ref Field" },
            ["constraint.expression"] = new[] { "表达式", "Expression" },
            ["constraint.added"] = new[] { "已添加约束", "Constraint added" },
            ["constraint.removed"] = new[] { "已删除约束", "Constraint removed" },
            ["constraint.fk_ok"] = new[] { "外键校验通过", "Foreign key validation passed" },
            ["constraint.fk_fail"] = new[] { "校验发现问题：{0} 处", "Validation found {0} issue(s)" },
            ["constraint.fk_invalid_status"] = new[] { "外键约束不合法", "Foreign key constraint invalid" },
            ["constraint.fk_detail_value"] = new[]
            {
                "外键不合法：第 {0} 行字段 {1}='{2}' 是 {3}/{4}.{5} 的外键，引用表中不存在该值",
                "FK invalid: row {0} field {1}='{2}' references {3}/{4}.{5}, value not found in ref table"
            },
            ["constraint.fk_detail_element"] = new[]
            {
                "外键不合法：第 {0} 行字段 {1} 的元素 '{2}' 在 {3}/{4}.{5} 中不存在",
                "FK invalid: row {0} field {1} element '{2}' was not found in {3}/{4}.{5}"
            },
            ["constraint.fk_array_hint"] = new[]
            {
                "这是一维数组。用逗号分开的每个元素都必须出现在引用列中，空单元格不检查。",
                "This is a one-dimensional array. Every comma-separated element must appear in the referenced column. An empty cell is skipped."
            },
            ["constraint.range_detail_element"] = new[]
            {
                "范围不合法：第 {0} 行字段 {1} 的元素 '{2}' 不在 [{3}, {4}] 内",
                "Range invalid: row {0} field {1} element '{2}' is outside [{3}, {4}]"
            },
            ["constraint.fk_detail_missing_table"] = new[]
            {
                "外键不合法：字段 {0} 引用 {1}/{2}.{3}，但引用表不存在",
                "FK invalid: field {0} references {1}/{2}.{3}, but ref table is missing"
            },
            ["constraint.fk_detail_incomplete"] = new[]
            {
                "外键不合法：字段 {0} 的外键配置不完整（{1}）",
                "FK invalid: field {0} has incomplete FK config ({1})"
            },
            ["constraint.fk_detail_more"] = new[]
            {
                "{0}（共 {1} 处）",
                "{0} ({1} issues)"
            },
            ["constraint.formula_done"] = new[] { "公式已计算，更新 {0} 个单元格", "Formula computed, {0} cell(s) updated" },
            ["constraint.help"] = new[]
            {
                "外键：目标字段值必须存在于引用表指定列，可用「校验外键」检查。一维数组（如 int[]）按逗号拆开，每个元素都要在引用列中。\n公式：在 {{}} 中写本表字段或 模块/表.字段，如 ({attack}-{defend})*2 或 {value}+{Test2Module/Skill.attack}。\n有公式约束的字段在表里不可编辑；改依赖字段会自动重算。表达式合法后自动全表算一遍。「全部重算」可手动再算。\n范围：整数或浮点列限制在最小值和最大值之间。表里该列左侧出现 ↔，按住左右拖可改数值，鼠标越快数值变得越快。一维数组则逐个元素检查，超出的单元格变红且不改写输入。最后点「保存」写入文件。",
                "FK: values must exist in the referenced column; use Validate FK. A one-dimensional array such as int[] is split on commas, and every element must appear in that column.\nFormula: write {field} or {Module/Table.field} inside braces, e.g. ({attack}-{defend})*2.\nFormula fields are read-only; changing dependencies auto-recalculates. A full apply runs when the formula becomes valid. Use Recalc All anytime.\nRange: integer or float columns are clamped between min and max. Drag ↔ on the left of the cell; faster mouse movement changes the value faster. One-dimensional arrays are checked per element; an out-of-range cell turns red and the text is kept. Click Save to persist."
            }
        };

        public static UniConfigLanguage Language
        {
            get
            {
                int v = UniConfigEditorSettings.instance.editorLanguage;
                return v == (int)UniConfigLanguage.English
                    ? UniConfigLanguage.English
                    : UniConfigLanguage.Chinese;
            }
            set
            {
                UniConfigEditorSettings.instance.editorLanguage = (int)value;
                UniConfigEditorSettings.instance.SaveSettings();
            }
        }

        public static bool IsChinese => Language == UniConfigLanguage.Chinese;

        public static string T(string key)
        {
            if (Table.TryGetValue(key, out string[] pair) && pair != null && pair.Length >= 2)
                return IsChinese ? pair[0] : pair[1];
            return key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(T(key), args);
        }
    }
}