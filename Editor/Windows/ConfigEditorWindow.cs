#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEditor;
using UnityEngine;

#endregion

namespace UniConfig.Editor
{
    public sealed class ConfigEditorWindow : EditorWindow
    {
        private const float TreePaneWidth = 280f;
        private const float ColWidth = 110f;
        private const float MiscNameColWidthScale = 1.5f;
        private const float RemarkColMinWidth = 220f;
        private const float RemarkEdgeMargin = 5f;
        private float _miscRemarkWidth = RemarkColMinWidth;
        private float _gridViewWidth;
        private float _gridViewHeight;
        private int _virtualRowFirst = -1;
        private int _virtualRowLast = -1;
        private float _virtualScrollY = float.NaN;
        private float _pageNavBudget = -1f;
        private const int VirtualRowOverscan = 8;
        private const float RowHeight = 20f;
        private const float HeaderRowHeight = 26f;
        private const float OpsRowHeight = 24f;
        private const float ColumnResizeHandle = 6f;
        private const float IndexColWidth = 56f;
        private const float RowReorderWidth = 40f;
        private const float RowDeleteWidth = 16f;
        private const float ColorTagColWidth = 22f;
        private const float TreeItemHeight = 20f;
        /// <summary>表格内容右缘少量留白。</summary>
        private const float GridScrollPadX = 4f;

        // 异步搜索
        private const double SearchDebounceSeconds = 0.2d;
        private const string UiStateModuleKey = "UniConfig.UI.SelectedModule";
        private const string UiStateTableKey = "UniConfig.UI.SelectedTable";
        private const string UiStateExpandedKey = "UniConfig.UI.ExpandedModules";
        private const string UiStatePageKey = "UniConfig.UI.DataPageIndex";
        private const string UiStateTreeSearchKey = "UniConfig.UI.TreeSearch";
        private const string UiStateDataSearchKey = "UniConfig.UI.DataSearch";
        private const string RenameControlName = "UniConfigTreeRename";
        private readonly HashSet<string> _columnsToDelete = new(StringComparer.Ordinal);
        private readonly Dictionary<string, CurveCellState> _curveCells = new(StringComparer.Ordinal);
        private int _headerEditField = -1;
        private int _headerRemarkField = -1;
        private bool _headerEditSawFocus;
        private bool _headerEditSelectAll;
        private string _headerEditBuffer;
        private string _headerEditOriginal;
        private string _resizeModule;
        private string _resizeTable;
        private string _resizeFieldName;
        private float _resizeMin;
        private float _resizeStartWidth;
        private float _resizeStartMouseX;
        private float _resizeLiveWidth;
        private int _resizeControlId;
        private int _headerDragField = -1;
        private int _headerDragDropIndex = -1;
        private int _headerDragControlId;
        private bool _headerDragActive;
        private Vector2 _headerDragPressScreen;
        private string _headerDragModule;
        private string _headerDragTable;
        private Rect _headerDragViewportScreen;
        private readonly List<HeaderDragSlot> _headerDragSlots = new();
        private int _rowDragIndex = -1;
        private int _rowDragDropIndex = -1;
        private int _rowDragControlId;
        private bool _rowDragActive;
        private Vector2 _rowDragPressScreen;
        private string _rowDragModule;
        private string _rowDragTable;
        private Rect _rowDragViewportScreen;
        private readonly List<RowDragSlot> _rowDragSlots = new();
        private readonly HashSet<string> _expandedModules = new(StringComparer.Ordinal);
        private readonly HashSet<string> _searchColumns = new(StringComparer.Ordinal);
        private readonly HashSet<string> _visibleColumns = new(StringComparer.Ordinal);

        private GUIStyle _cellStyle;
        private GUIStyle _rangePartStyle;
        private int _dataPageIndex;
        private string _dataSearch = string.Empty;
        private bool _dirty;
        private List<int> _displayRowIndices = new();
        private Vector2 _gridScroll;
        private GUIStyle _headerStyle;
        private GUIStyle _columnTitleStyle;
        private GUIStyle _colMoveLeft;
        private GUIStyle _colMoveMid;
        private GUIStyle _colMoveRight;
        private GUIStyle _rowDeleteStyle;
        private bool _isSearching;
        private GUIStyle _paneTitleStyle;
        private int _readyItemCount = -1;
        private string _readySearchPattern = string.Empty;
        private string _renameBuffer;
        private bool _renameFocusPending;
        private string _renameModule;
        private string _renameSyncKey;
        private string _renameTable;
        private RenameTarget _renameTarget;
        private bool _searchColumnsInitialized;
        private bool _searchDirty;
        private double _searchDirtyAt;
        private int _searchJobId;

        private string _selectedModule;
        private string _selectedTable;
        private string _status = string.Empty;
        private bool _stylesReady;
        private GUIStyle _treeItemStyle;

        private Vector2 _treeScroll;

        private string _treeSearch = string.Empty;
        private bool _visibleColumnsInitialized;
        private bool _rangeDragActive;
        private bool _showFieldRemarks;
        private int _remarkFieldIndex;
        private Vector2 _remarkListScroll;
        private double _rangeDragValue;
        private string _rangeEditKey;
        private string _rangeEditText;
        private Rect _rangeEditScreenRect;
        private ConfigTable _rangeEditTable;
        private int _rangeEditRow = -1;
        private ConfigField _rangeEditField;
        private double _rangeEditMin;
        private double _rangeEditMax;
        private string _extRangeKey;
        private string _extRangeText;
        private ConfigTable _extRangeTable;
        private int _extRangeRow = -1;
        private ConfigField _extRangeField;
        private bool _extRangeMax;
        private NumericEdit _numericEdit;
        private NumericEdit _numericEditFrame;

        private Color GridLine => EditorGUIUtility.isProSkin
            ? new Color(0.12f, 0.12f, 0.12f, 1f)
            : new Color(0.65f, 0.65f, 0.65f, 1f);

        private Color HeaderBg => EditorGUIUtility.isProSkin
            ? new Color(0.22f, 0.22f, 0.22f, 1f)
            : new Color(0.82f, 0.82f, 0.82f, 1f);

        private Color RowEven => EditorGUIUtility.isProSkin
            ? new Color(0.19f, 0.19f, 0.19f, 1f)
            : new Color(0.96f, 0.96f, 0.96f, 1f);

        private Color RowOdd => EditorGUIUtility.isProSkin
            ? new Color(0.16f, 0.16f, 0.16f, 1f)
            : Color.white;

        private Color RowMatch => EditorGUIUtility.isProSkin
            ? new Color(0.28f, 0.32f, 0.18f, 1f)
            : new Color(0.90f, 0.95f, 0.75f, 1f);

        private Color SelectedItem => EditorGUIUtility.isProSkin
            ? new Color(0.17f, 0.36f, 0.53f, 1f)
            : new Color(0.24f, 0.48f, 0.90f, 0.35f);

        private Color HeaderPressBg => EditorGUIUtility.isProSkin
            ? new Color(0.34f, 0.34f, 0.34f, 1f)
            : new Color(0.68f, 0.68f, 0.68f, 1f);

        private Color HeaderDragBg => EditorGUIUtility.isProSkin
            ? new Color(0.18f, 0.36f, 0.52f, 1f)
            : new Color(0.62f, 0.78f, 0.95f, 1f);

        private Color HeaderDropLine => EditorGUIUtility.isProSkin
            ? new Color(0.40f, 0.72f, 1f, 1f)
            : new Color(0.12f, 0.40f, 0.78f, 1f);

        private Color FkErrorCell => EditorGUIUtility.isProSkin
            ? new Color(0.42f, 0.22f, 0.22f, 1f)
            : new Color(1f, 0.78f, 0.78f, 1f);

        private Color FkErrorBorder => EditorGUIUtility.isProSkin
            ? new Color(0.92f, 0.55f, 0.55f, 1f)
            : new Color(0.82f, 0.38f, 0.38f, 1f);

        private Color FkErrorText => EditorGUIUtility.isProSkin
            ? new Color(0.95f, 0.62f, 0.62f, 1f)
            : new Color(0.78f, 0.28f, 0.28f, 1f);

        private readonly ConfigEditHistory _history = new();
        private ConfigUndoAnchor _undoAnchor;
        private bool _handlingUnityUndo;
        private int _suppressCellWrite;

        private void OnEnable()
        {
            minSize = new Vector2(800, 360);
            _history.Changed = OnHistoryApplied;
            _history.RefreshRow = RefreshHistoryRow;
            _history.RemapColumn = RemapColumnName;
            _history.ShowColumn = ShowHistoryColumn;
            _history.HideColumn = HideHistoryColumn;
            _history.Retarget = RetargetHistoryNames;
            _history.Focus = FocusHistory;
            _history.ClearSelection = ClearHistorySelection;
            _history.RecordStep = RegisterHistoryStep;
            _history.DiscardStep = DiscardHistoryStep;
            _history.StepsCleared = ClearHistorySteps;
            _undoAnchor = CreateInstance<ConfigUndoAnchor>();
            _undoAnchor.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontUnloadUnusedAsset;
            Undo.undoRedoEvent += OnUnityUndoRedo;
            UniConfigEditorSettings.instance.EnsureDefaultRowColorTags();
            EditorConfigMgr.EnsureLoaded();
            EditorConfigMgr.EditorDataChanged -= OnAgentDataChanged;
            EditorConfigMgr.EditorDataChanged += OnAgentDataChanged;
            titleContent = Content("UniConfig", null, "ScriptableObject Icon", "d_ScriptableObject Icon");
            // 域重载后延迟恢复，确保模块列表已就绪
            EditorApplication.delayCall += RestoreUiStateAfterReload;
            EnumRepair.SchedulePrompt();
        }

        private void RestoreUiStateAfterReload()
        {
            // 窗口可能已关闭
            if (this == null) return;
            RestoreUiState();
            Repaint();
        }

        private void OnAgentDataChanged()
        {
            if (!string.IsNullOrEmpty(_selectedTable) &&
                EditorConfigMgr.FindTable(_selectedTable) == null)
                _selectedTable = null;
            if (!string.IsNullOrEmpty(_selectedModule) &&
                EditorConfigMgr.GetModule(_selectedModule) == null)
            {
                _selectedModule = null;
                _selectedTable = null;
            }

            _history.Break();
            Repaint();
        }

        private void OnDisable()
        {
            EditorConfigMgr.EditorDataChanged -= OnAgentDataChanged;
            Undo.undoRedoEvent -= OnUnityUndoRedo;
            ClearHistorySteps();
            if (_undoAnchor != null)
            {
                DestroyImmediate(_undoAnchor);
                _undoAnchor = null;
            }

            if (_rangeDragActive)
            {
                _rangeDragActive = false;
                EditorGUIUtility.SetWantsMouseJumping(0);
            }

            PersistUiState();
            EditorApplication.delayCall -= RestoreUiStateAfterReload;
            if (UniConfigEditorSettings.instance.autoSaveOnClose && _dirty)
                try
                {
                    EditorConfigMgr.SaveAll();
                    _dirty = false;
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
        }

        private void PersistUiState()
        {
            SessionState.SetString(UiStateModuleKey, _selectedModule ?? string.Empty);
            SessionState.SetString(UiStateTableKey, _selectedTable ?? string.Empty);
            SessionState.SetString(UiStateExpandedKey, string.Join("\n", _expandedModules));
            SessionState.SetInt(UiStatePageKey, _dataPageIndex);
            SessionState.SetString(UiStateTreeSearchKey, _treeSearch ?? string.Empty);
            SessionState.SetString(UiStateDataSearchKey, _dataSearch ?? string.Empty);
        }

        private void RestoreUiState()
        {
            EditorConfigMgr.EnsureLoaded();

            string expanded = SessionState.GetString(UiStateExpandedKey, string.Empty);
            _expandedModules.Clear();
            if (!string.IsNullOrEmpty(expanded))
            {
                string[] parts = expanded.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                    _expandedModules.Add(parts[i]);
            }

            _treeSearch = SessionState.GetString(UiStateTreeSearchKey, string.Empty);
            _dataSearch = SessionState.GetString(UiStateDataSearchKey, string.Empty);

            string moduleName = SessionState.GetString(UiStateModuleKey, string.Empty);
            string tableName = SessionState.GetString(UiStateTableKey, string.Empty);
            int page = SessionState.GetInt(UiStatePageKey, 0);

            if (string.IsNullOrEmpty(moduleName))
                return;

            ConfigModule module = EditorConfigMgr.GetModule(moduleName);
            if (module == null)
                return;

            _expandedModules.Add(moduleName);

            if (!string.IsNullOrEmpty(tableName) && module.FindTable(tableName) != null)
            {
                // 直接恢复选中并加载，避免 SelectTable 把页码清零后再设
                _selectedModule = moduleName;
                _selectedTable = tableName;
                _dataPageIndex = Mathf.Max(0, page);
                _searchColumnsInitialized = false;
                _visibleColumnsInitialized = false;
                ClearGridFocus();
                RequestLoadCurrentTable(module.FindTable(tableName));
                MarkSearchDirty();
            }
            else
            {
                _selectedModule = moduleName;
                _selectedTable = null;
            }
        }

        private void OnGUI()
        {
            try
            {
            EnsureStyles();
            if (_suppressCellWrite > 0)
            {
                GUIUtility.keyboardControl = 0;
                GUIUtility.hotControl = 0;
                EditorGUIUtility.editingTextField = false;
                GUI.FocusControl(null);
            }
            if (Event.current != null && !string.IsNullOrEmpty(_resizeFieldName))
                EditorGUIUtility.AddCursorRect(new Rect(0f, 0f, position.width, position.height),
                    MouseCursor.ResizeHorizontal);
            UpdateHeaderDrag(Event.current);
            UpdateRowDrag(Event.current);
            if (Event.current != null && Event.current.type == EventType.MouseDown)
                _history.NotePointerDown();
            if (_rangeDragActive && GUIUtility.hotControl == 0)
            {
                _rangeDragActive = false;
                EditorGUIUtility.SetWantsMouseJumping(0);
            }

            // 必须在 TextField 之前拦截，否则 Enter 会被输入框吞掉。
            // 撤销交给 Unity Undo，这里不再截 Ctrl+Z。
            if (TryHandleRenameHotkeys() || TryHandleHeaderEditHotkeys())
                return;

            Event guiEvent = Event.current;
            _numericEditFrame = null;
            if (guiEvent.type == EventType.KeyDown &&
                (guiEvent.keyCode == KeyCode.Return || guiEvent.keyCode == KeyCode.KeypadEnter) &&
                _numericEdit != null &&
                string.Equals(GUI.GetNameOfFocusedControl(), _numericEdit.ControlName, StringComparison.Ordinal))
            {
                GUIUtility.keyboardControl = 0;
                EditorGUIUtility.editingTextField = false;
                guiEvent.Use();
                Repaint();
            }

            if (guiEvent.type == EventType.MouseDown && guiEvent.button == 0)
                FlushNumericEditsIfPointerOutside();

            // 按钮不拿键盘焦点。先清掉，后面真正点到的输入框会再拿到焦点，点在别处则结束编辑。
            int focusedControl = GUIUtility.keyboardControl;
            bool clearFocus = guiEvent.type == EventType.MouseDown && guiEvent.button == 0 && focusedControl != 0;
            if (clearFocus)
                GUIUtility.keyboardControl = 0;

            // 工具栏、中间区域、状态栏分成三截固定高度。否则中间的弹性表格会把底栏推出窗口，分页只剩上半截。
            float barH = ToolbarStripHeight();
            GUILayout.BeginArea(new Rect(0f, 0f, position.width, barH));
            DrawMainToolbar();
            GUILayout.EndArea();

            float bodyH = Mathf.Max(0f, position.height - barH - barH);
            GUILayout.BeginArea(new Rect(0f, barH, position.width, bodyH));
            EditorGUILayout.BeginHorizontal(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawTreePane();
            DrawVerticalSplitter();
            DrawDataPane();
            EditorGUILayout.EndHorizontal();
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(0f, position.height - barH, position.width, barH));
            DrawStatusBar();
            GUILayout.EndArea();
            HandleRenameClickOutside();

            // 点在输入框外时，光标要等重绘才消失。没人重新拿走焦点就立刻重画。
            if (clearFocus && GUIUtility.keyboardControl == 0)
            {
                EditorGUIUtility.editingTextField = false;
                Repaint();
            }

            EndNumericEditFrame();
            FinishColumnResizeIfReleased(Event.current);
            FlushExtensionRangeEditIfUnfocused();
            _history.SealIfUnfocused(GUI.GetNameOfFocusedControl());
            }
            finally
            {
                if (_suppressCellWrite > 0)
                    _suppressCellWrite--;
            }
        }

        [MenuItem("UniConfig/Config Editor")]
        public static void Open()
        {
            ConfigEditorWindow window = GetWindow<ConfigEditorWindow>("UniConfig");
            window.minSize = new Vector2(800, 360);
            window.Show();
        }

        public static void Toggle()
        {
            ConfigEditorWindow[] windows = Resources.FindObjectsOfTypeAll<ConfigEditorWindow>();
            bool any = false;
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] == null)
                    continue;
                any = true;
                windows[i].Close();
            }

            if (!any)
                Open();
        }

        // 内联重命名（类似 Hierarchy）
        private enum RenameTarget
        {
            None,
            Module,
            Table
        }

        #region Toolbar

        private void DrawMainToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            if (ToolbarButton(UniConfigLoc.T("load"), UniConfigLoc.T("load.tip"), "Refresh", "d_Refresh"))
            {
                EditorConfigMgr.Reload();
                _history.Break();
                // 重新加载会换成新的表对象，同步键不变的话不会再次发起读取，加载提示会一直停着。
                _renameSyncKey = null;
                _curveCells.Clear();
                CancelHeaderEdit();
                _status = UniConfigLoc.T("status.loaded_config");
                Repaint();
            }

            if (ToolbarButton(UniConfigLoc.T("save"), UniConfigLoc.T("save_all.tip"), "SaveAs", "d_SaveAs"))
                TryAction(() =>
                {
                    int removed = EditorConfigMgr.SaveAll();
                    _dirty = false;
                    _status = removed > 0
                        ? UniConfigLoc.F("status.saved_all_skip", removed)
                        : UniConfigLoc.T("status.saved_all");
                });

            if (ToolbarButton(UniConfigLoc.T("gen_cs"), UniConfigLoc.T("gen_cs.tip"), "cs Script Icon",
                    "d_cs Script Icon"))
                TryAction(() =>
                {
                    PersistUiState();
                    string path = EditorConfigMgr.GenerateCsharp();
                    _status = EditorConfigMgr.ExportWaitsForCompile
                        ? UniConfigLoc.F("status.generated_then_export", path)
                        : UniConfigLoc.F("status.generated_and_exported", path);
                });

            if (ToolbarButton(UniConfigLoc.T("export"), UniConfigLoc.T("export.tip"), "Prefab Icon", "d_Prefab Icon"))
                TryAction(() =>
                {
                    PersistUiState();
                    EditorConfigMgr.ExportConfigs();
                    _status = UniConfigLoc.T("status.exported");
                });

            EditorGUI.BeginChangeCheck();
            bool autoSave = EditorGUILayout.ToggleLeft(
                new GUIContent(UniConfigLoc.T("auto_save"), UniConfigLoc.T("auto_save.tip")),
                UniConfigEditorSettings.instance.autoSaveOnClose,
                GUILayout.Width(UniConfigLoc.IsChinese ? 72 : 88));
            if (EditorGUI.EndChangeCheck())
            {
                UniConfigEditorSettings.instance.autoSaveOnClose = autoSave;
                UniConfigEditorSettings.instance.SaveSettings();
            }

            if (ToolbarButton(UniConfigLoc.T("settings"), UniConfigLoc.T("settings.tip"), "Settings", "d_Settings",
                    "SettingsIcon"))
                UniConfigSettingsWindow.Open();

            if (_dirty)
                GUILayout.Label(UniConfigLoc.T("unsaved"), EditorStyles.miniLabel);

            GUILayout.FlexibleSpace();
            GUILayout.Label(UniConfigLoc.T("language"), EditorStyles.miniLabel,
                GUILayout.Width(UniConfigLoc.IsChinese ? 28 : 52));
            EditorGUI.BeginChangeCheck();
            int lang = EditorGUILayout.Popup(
                (int)UniConfigLoc.Language,
                new[] { "中文", "English" },
                EditorStyles.toolbarPopup,
                GUILayout.Width(80));
            if (EditorGUI.EndChangeCheck())
            {
                UniConfigLoc.Language = (UniConfigLanguage)lang;
                Repaint();
            }

            EditorGUILayout.EndHorizontal();
        }

        private static float ToolbarStripHeight()
        {
            float height = EditorStyles.toolbar.fixedHeight;
            float button = EditorStyles.toolbarButton.CalcHeight(new GUIContent("Ag"), 80f);
            height = Mathf.Max(height, button);
            if (height < 1f)
                height = EditorStyles.toolbar.CalcHeight(GUIContent.none, 100f);
            return Mathf.Max(height, 21f);
        }

        private static float ToolbarButtonWidth(string text, bool hasIcon)
        {
            float width = EditorStyles.toolbarButton.CalcSize(new GUIContent(text ?? string.Empty)).x;
            if (hasIcon)
                width += 18f;
            return Mathf.Max(width + 8f, 36f);
        }

        private static bool ToolbarButton(string text, string tooltip, params string[] icons)
        {
            GUIContent content = Content(text, tooltip, icons);
            // 不要对带大图图标的 GUIContent 做 CalcSize，否则会按贴图原始尺寸把按钮撑得极宽
            return GUILayout.Button(content, EditorStyles.toolbarButton,
                GUILayout.Width(ToolbarButtonWidth(text, content.image != null)), GUILayout.ExpandWidth(false));
        }

        private static bool ToolbarButton(Rect rect, string text, string tooltip, params string[] icons)
        {
            return GUI.Button(rect, Content(text, tooltip, icons), EditorStyles.toolbarButton);
        }

        #endregion

        #region Tree Pane

        private void DrawTreePane()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(TreePaneWidth), GUILayout.ExpandHeight(true));
            DrawModuleToolbar();
            DrawTreeSearchBar();

            _treeScroll = EditorGUILayout.BeginScrollView(_treeScroll, GUILayout.ExpandHeight(true));

            foreach (ConfigModule module in EditorConfigMgr.Modules.Values.OrderBy(m => m.moduleName))
            {
                bool moduleMatch = MatchRegex(module.moduleName, _treeSearch);
                List<ConfigTable> matchedTables = GetMatchedTables(module, out bool anyTableMatch);
                if (!string.IsNullOrEmpty(_treeSearch) && !moduleMatch && !anyTableMatch)
                    continue;

                bool forceExpand = !string.IsNullOrEmpty(_treeSearch) && anyTableMatch;
                bool expanded = forceExpand || _expandedModules.Contains(module.moduleName);
                DrawModuleItem(module, expanded, forceExpand);

                if (!expanded) continue;

                IEnumerable<ConfigTable> tablesToShow = string.IsNullOrEmpty(_treeSearch) || moduleMatch
                    ? module.tables.OrderBy(t => t.tableName)
                    : matchedTables;

                foreach (ConfigTable table in tablesToShow)
                    DrawTableItem(module, table);
            }

            GUILayoutUtility.GetRect(0, 40, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawModuleToolbar()
        {
            bool hasModule = !string.IsNullOrEmpty(_selectedModule);

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            if (ToolbarButton(UniConfigLoc.T("new_module"), UniConfigLoc.T("new_module.tip"), "Toolbar Plus",
                    "d_Toolbar Plus"))
                CreateModuleAndRename();

            using (new EditorGUI.DisabledScope(!hasModule))
            {
                if (ToolbarButton(UniConfigLoc.T("add_table"), UniConfigLoc.T("add_table.tip"), "Toolbar Plus",
                        "d_Toolbar Plus"))
                    CreateTableAndRename(_selectedModule);

                if (ToolbarButton(UniConfigLoc.T("add_misc_table"), UniConfigLoc.T("add_misc_table.tip"),
                        "Toolbar Plus", "d_Toolbar Plus"))
                    CreateTableAndRename(_selectedModule, true);

                if (ToolbarButton(UniConfigLoc.T("rename"), UniConfigLoc.T("rename_module.tip"), "editicon.sml",
                        "d_editicon.sml"))
                    BeginRenameModule(_selectedModule);

                if (ToolbarButton(UniConfigLoc.T("delete"), UniConfigLoc.T("delete_module.tip"), "TreeEditor.Trash",
                        "d_TreeEditor.Trash"))
                    DeleteSelectedModule();
            }

            EditorGUILayout.EndHorizontal();

            // 导出器始终显示；未选中模块时禁用
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            using (new EditorGUI.DisabledScope(!hasModule))
            {
                GUILayout.Label(UniConfigLoc.T("exporter"), GUILayout.Width(UniConfigLoc.IsChinese ? 40 : 56));
                string[] exporterFullNames = EditorConfigMgr.ExporterTypeNames.ToArray();
                string[] exporterLabels = exporterFullNames.Length > 0
                    ? exporterFullNames.Select(GetExporterLabel).ToArray()
                    : new[] { UniConfigLoc.T("no_exporter") };

                ConfigModule module = CurrentModule();
                int exporterIndex = 0;
                if (module != null && exporterFullNames.Length > 0)
                    exporterIndex = Mathf.Max(0, Array.IndexOf(exporterFullNames, module.exporterTypeFullName));

                int newIndex = EditorGUILayout.Popup(exporterIndex, exporterLabels, EditorStyles.toolbarPopup);
                if (hasModule && module != null && exporterFullNames.Length > 0 && newIndex != exporterIndex)
                {
                    EditorConfigMgr.SetModuleExporter(module.moduleName, exporterFullNames[newIndex]);
                    _dirty = true;
                    _status = UniConfigLoc.F("status.exporter_updated", exporterLabels[newIndex]);
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawTreeSearchBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            // 不额外画搜索图标：toolbarSearchField 自带图标，避免与列表首项重叠
            _treeSearch = EditorGUILayout.TextField(_treeSearch ?? string.Empty, EditorStyles.toolbarSearchField);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawModuleItem(ConfigModule module, bool expanded, bool forceExpand)
        {
            Rect rect = GUILayoutUtility.GetRect(0, TreeItemHeight, GUILayout.ExpandWidth(true));
            bool selected = _selectedModule == module.moduleName && string.IsNullOrEmpty(_selectedTable);

            if (Event.current.type == EventType.Repaint)
                if (selected || (_selectedModule == module.moduleName && !string.IsNullOrEmpty(_selectedTable)))
                {
                    // 选中模块或其子表时，模块行用稍弱高亮
                    Color bg = selected ? SelectedItem : SelectedItem * new Color(1, 1, 1, 0.35f);
                    if (!selected) bg.a = 0.25f;
                    EditorGUI.DrawRect(rect,
                        selected ? SelectedItem : new Color(SelectedItem.r, SelectedItem.g, SelectedItem.b, 0.2f));
                }

            // folder icon：点击可折叠/展开
            Rect foldRect = new(rect.x + 2, rect.y + 2, 16, 16);
            Texture2D folderIcon = LoadIcon(expanded ? "FolderOpened Icon" : "Folder Icon");
            if (folderIcon != null)
                GUI.DrawTexture(foldRect, folderIcon, ScaleMode.ScaleToFit);

            Rect labelRect = new(rect.x + 22, rect.y, rect.width - 24, rect.height);

            if (_renameTarget == RenameTarget.Module && _renameModule == module.moduleName)
                DrawInlineRename(labelRect);
            else if (Event.current.type == EventType.Repaint)
                _treeItemStyle.Draw(labelRect, module.moduleName, false, false, selected, false);

            if (_renameTarget == RenameTarget.Module && _renameModule == module.moduleName)
                return;

            if (forceExpand)
                _expandedModules.Add(module.moduleName);

            // 点模块行切换折叠。搜索强制展开时只选中，避免一点就收回。
            if (Event.current.type == EventType.MouseDown &&
                Event.current.button == 0 &&
                rect.Contains(Event.current.mousePosition))
            {
                SelectModule(module.moduleName, !forceExpand);
                Event.current.Use();
            }
        }

        private void DrawTableItem(ConfigModule module, ConfigTable table)
        {
            Rect rect = GUILayoutUtility.GetRect(0, TreeItemHeight, GUILayout.ExpandWidth(true));
            bool selected = _selectedModule == module.moduleName && _selectedTable == table.tableName;

            if (Event.current.type == EventType.Repaint && selected)
                EditorGUI.DrawRect(rect, SelectedItem);

            Rect iconRect = new(rect.x + 22, rect.y + 2, 16, 16);
            Texture2D icon = LoadIcon("TextAsset Icon");
            if (icon != null)
                GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);

            Rect labelRect = new(rect.x + 42, rect.y, rect.width - 44, rect.height);
            string label = table.misc
                ? table.tableName + " · " + UniConfigLoc.T("misc_table")
                : table.tableName;

            if (_renameTarget == RenameTarget.Table &&
                _renameModule == module.moduleName &&
                _renameTable == table.tableName)
                DrawInlineRename(labelRect);
            else if (Event.current.type == EventType.Repaint)
                _treeItemStyle.Draw(labelRect, label, false, false, selected, false);

            if (_renameTarget == RenameTarget.Table &&
                _renameModule == module.moduleName &&
                _renameTable == table.tableName)
                return;

            if (Event.current.type == EventType.MouseDown &&
                Event.current.button == 0 &&
                rect.Contains(Event.current.mousePosition))
            {
                SelectTable(module.moduleName, table.tableName);
                Event.current.Use();
            }
        }

        private void CreateModuleAndRename()
        {
            TryAction(() =>
            {
                string name = EditorConfigMgr.GenerateUniqueModuleName();
                ConfigModule module = EditorConfigMgr.CreateModule(name);
                _expandedModules.Add(module.moduleName);
                SelectModule(module.moduleName, false);
                BeginRenameModule(module.moduleName);
                _status = UniConfigLoc.F("status.module_created", module.moduleName);
            });
        }

        private void CreateTableAndRename(string moduleName, bool misc = false)
        {
            if (string.IsNullOrEmpty(moduleName))
            {
                EditorUtility.DisplayDialog("UniConfig", UniConfigLoc.T("select_module_first"), UniConfigLoc.T("ok"));
                return;
            }

            TryAction(() =>
            {
                string name = EditorConfigMgr.GenerateUniqueTableName(moduleName);
                ConfigTable table = EditorConfigMgr.CreateTable(moduleName, name, misc);
                _expandedModules.Add(moduleName);
                SelectTable(moduleName, table.tableName);
                BeginRenameTable(moduleName, table.tableName);
                _status = UniConfigLoc.F("status.table_created", moduleName, table.tableName);
            });
        }

        private void DeleteSelectedModule()
        {
            if (string.IsNullOrEmpty(_selectedModule)) return;
            string moduleName = _selectedModule;
            if (!EditorUtility.DisplayDialog(UniConfigLoc.T("delete_module.title"),
                    UniConfigLoc.F("delete_module.msg", moduleName),
                    UniConfigLoc.T("delete"), UniConfigLoc.T("cancel")))
                return;

            TryAction(() =>
            {
                ConfigModule module = EditorConfigMgr.GetModule(moduleName);
                if (module?.tables != null)
                {
                    for (int i = 0; i < module.tables.Count; i++)
                        EditorConfigMgr.EnsureTableDataLoaded(module.tables[i]);
                }

                _history.RecordModuleDeleted(module, UniConfigLoc.T("edit.delete_module"));
                EditorConfigMgr.DeleteModule(moduleName);
                _expandedModules.Remove(moduleName);
                if (_selectedModule == moduleName)
                {
                    _selectedModule = null;
                    _selectedTable = null;
                }

                _status = UniConfigLoc.T("status.module_deleted");
            });
        }

        private void DeleteSelectedTable()
        {
            if (string.IsNullOrEmpty(_selectedModule) || string.IsNullOrEmpty(_selectedTable)) return;
            string moduleName = _selectedModule;
            string tableName = _selectedTable;
            if (!EditorUtility.DisplayDialog(UniConfigLoc.T("delete_table.title"),
                    UniConfigLoc.F("delete_table.msg", moduleName, tableName),
                    UniConfigLoc.T("delete"), UniConfigLoc.T("cancel")))
                return;

            TryAction(() =>
            {
                ConfigModule module = EditorConfigMgr.GetModule(moduleName);
                ConfigTable table = module?.FindTable(tableName);
                if (table == null)
                    return;
                EditorConfigMgr.EnsureTableDataLoaded(table);
                int index = module.tables.IndexOf(table);
                _history.RecordTableDeleted(moduleName, table, index, UniConfigLoc.T("edit.delete_table"));
                EditorConfigMgr.DeleteTable(moduleName, tableName);
                if (_selectedModule == moduleName && _selectedTable == tableName)
                    _selectedTable = null;
                _status = UniConfigLoc.T("status.table_deleted");
            });
        }

        private void BeginRenameModule(string moduleName)
        {
            _renameTarget = RenameTarget.Module;
            _renameModule = moduleName;
            _renameTable = null;
            _renameBuffer = moduleName;
            _renameFocusPending = true;
            Repaint();
        }

        private void BeginRenameTable(string moduleName, string tableName)
        {
            _renameTarget = RenameTarget.Table;
            _renameModule = moduleName;
            _renameTable = tableName;
            _renameBuffer = tableName;
            _renameFocusPending = true;
            Repaint();
        }

        private void DrawInlineRename(Rect rect)
        {
            if (_renameFocusPending && Event.current.type == EventType.Repaint)
            {
                EditorGUI.FocusTextInControl(RenameControlName);
                _renameFocusPending = false;
            }

            GUI.SetNextControlName(RenameControlName);
            _renameBuffer = EditorGUI.TextField(rect, _renameBuffer ?? string.Empty);
        }

        /// <summary>
        /// 处理重命名快捷键。返回 true 表示已提交/取消并应结束本帧 GUI。
        /// </summary>
        private bool TryHandleRenameHotkeys()
        {
            if (_renameTarget == RenameTarget.None)
                return false;

            Event e = Event.current;
            if (e.type != EventType.KeyDown)
                return false;

            bool isEnter = e.keyCode == KeyCode.Return ||
                           e.keyCode == KeyCode.KeypadEnter ||
                           e.character == '\n' ||
                           e.character == '\r';
            bool isEscape = e.keyCode == KeyCode.Escape;

            if (!isEnter && !isEscape)
                return false;

            e.Use();
            GUIUtility.hotControl = 0;
            GUIUtility.keyboardControl = 0;
            GUI.FocusControl(null);

            if (isEscape)
                CancelRename();
            else
                CommitRename();

            Repaint();
            return true;
        }

        private void CommitRename()
        {
            if (_renameTarget == RenameTarget.None) return;

            RenameTarget target = _renameTarget;
            string module = _renameModule;
            string table = _renameTable;
            string newName = (_renameBuffer ?? string.Empty).Trim();
            CancelRename();

            if (string.IsNullOrEmpty(newName))
            {
                _status = UniConfigLoc.T("status.name_empty");
                return;
            }

            TryAction(() =>
            {
                if (target == RenameTarget.Module)
                {
                    if (newName != module)
                    {
                        EditorConfigMgr.RenameModule(module, newName);
                        _history.RecordModuleRenamed(module, newName, UniConfigLoc.T("edit.rename"));
                        if (_expandedModules.Remove(module))
                            _expandedModules.Add(newName);
                        if (_selectedModule == module)
                            _selectedModule = newName;
                        _status = UniConfigLoc.F("status.module_renamed", newName);
                    }
                }
                else if (target == RenameTarget.Table)
                {
                    if (newName != table)
                    {
                        EditorConfigMgr.RenameTable(module, table, newName);
                        _history.RecordTableRenamed(module, table, newName, UniConfigLoc.T("edit.rename"));
                        if (_selectedModule == module && _selectedTable == table)
                            _selectedTable = newName;
                        _status = UniConfigLoc.F("status.table_renamed", newName);
                    }
                }
            });
        }

        private void CancelRename()
        {
            _renameTarget = RenameTarget.None;
            _renameModule = null;
            _renameTable = null;
            _renameBuffer = null;
            _renameFocusPending = false;
            GUIUtility.hotControl = 0;
            GUIUtility.keyboardControl = 0;
            GUI.FocusControl(null);
        }

        private List<ConfigTable> GetMatchedTables(ConfigModule module, out bool anyMatch)
        {
            List<ConfigTable> list = new();
            anyMatch = false;
            if (module?.tables == null) return list;

            foreach (ConfigTable table in module.tables)
                if (MatchRegex(table.tableName, _treeSearch))
                {
                    list.Add(table);
                    anyMatch = true;
                }

            list.Sort((a, b) => string.CompareOrdinal(a.tableName, b.tableName));
            return list;
        }

        #endregion

        #region Data Pane

        private void DrawDataPane()
        {
            // 固定为窗口剩余宽度：否则工具栏的最小宽度会把整个数据区撑出窗口，表格视口右侧被裁掉
            float paneWidth = Mathf.Max(0f, position.width - TreePaneWidth - 1f);
            EditorGUILayout.BeginVertical(GUILayout.Width(paneWidth), GUILayout.ExpandHeight(true));

            ConfigModule module = CurrentModule();
            ConfigTable table = CurrentTable();

            if (module == null || table == null)
            {
                EditorGUILayout.HelpBox(UniConfigLoc.T("select_hint"), MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            string syncKey = module.moduleName + "/" + table.tableName;
            if (_renameSyncKey != syncKey)
            {
                _renameSyncKey = syncKey;
                CancelHeaderDrag();
                CancelRowDrag();
                ClearGridFocus();
                _remarkFieldIndex = 0;
                _dataPageIndex = 0;
                _gridScroll = Vector2.zero;
                _virtualRowFirst = -1;
                _virtualRowLast = -1;
                _virtualScrollY = float.NaN;
                ResetAsyncSearchState();
                ResetColumnSelections(table);
                RequestLoadCurrentTable(table);
            }

            if (!table.dataLoaded || table.isLoading)
            {
                DrawDataToolbar(module, table);
                DrawTableLoadingState(table);
                EditorGUILayout.EndVertical();
                return;
            }

            SyncColumnSelections(table);
            if (EditorConfigMgr.EnsureAutoRowId(table))
            {
                _dirty = true;
                _searchColumns.Add(UniConfigEditorSettings.AutoRowIdFieldName);
            }
            ConstraintEvaluator.EnsureForeignKeyState(table);
            DrawDataToolbar(module, table);
            TickAsyncSearch(table);
            DrawGridTopDivider();

            bool searching = _isSearching || (_searchDirty && !string.IsNullOrEmpty(_dataSearch));
            float pageH = ToolbarStripHeight();
            Rect block = GUILayoutUtility.GetRect(0f, 0f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            float reserved = Mathf.Min(pageH, Mathf.Max(0f, block.height));
            Rect pageRect = new(block.x, block.yMax - reserved, block.width, reserved);
            Rect gridRect = new(block.x, block.y, block.width, Mathf.Max(0f, block.height - reserved));

            if (searching)
                DrawSpreadsheetHeadersOnly(table, gridRect);
            else
                DrawSpreadsheet(table, gridRect);
            DrawPaginationBar(table, pageRect, !searching);
            if (searching)
                Repaint();

            EditorGUILayout.EndVertical();
        }

        private void RequestLoadCurrentTable(ConfigTable table)
        {
            if (table == null || table.dataLoaded || table.isLoading)
                return;

            _status = UniConfigLoc.F("status.loading", table.moduleName, table.tableName);
            EditorConfigMgr.RequestTableDataLoad(table, () =>
            {
                if (table.dataLoaded)
                {
                    ResetColumnSelections(table);
                    MarkSearchDirty();
                    _status = UniConfigLoc.F("status.loaded", table.moduleName, table.tableName, table.items.Count);
                }
                else
                {
                    _status = UniConfigLoc.F("status.load_failed", table.moduleName, table.tableName);
                }

                Repaint();
            });
        }

        private void DrawTableLoadingState(ConfigTable table)
        {
            EditorGUILayout.Space(40);
            int dots = (int)(EditorApplication.timeSinceStartup * 3d) % 4;
            string suffix = new('.', dots);
            EditorGUILayout.HelpBox(
                UniConfigLoc.F("loading_help", table.moduleName, table.tableName, suffix),
                MessageType.Info);
            if (table.isLoading || !table.dataLoaded)
                Repaint();
        }

        private void DrawPaginationBar(ConfigTable table, Rect bar, bool interactive)
        {
            int pageSize = GetPageSize(table);
            List<int> matched = _displayRowIndices ?? new List<int>();
            int total = matched.Count;
            int pageCount = total == 0
                ? 1
                : Mathf.Max(1, Mathf.CeilToInt(total / (float)pageSize));
            if (_dataPageIndex >= pageCount)
                _dataPageIndex = pageCount - 1;
            if (_dataPageIndex < 0)
                _dataPageIndex = 0;

            // 宽表会把布局矩形撑出窗口。GUIClip 不可访问，用窗口右缘把 > 收回可见范围。
            float visibleRight = position.width - 8f;
            if (bar.xMax > visibleRight)
                bar.xMax = Mathf.Max(bar.x, visibleRight);

            if (Event.current.type == EventType.Repaint && bar.width > 1f && bar.height > 1f)
                EditorStyles.toolbar.Draw(bar, false, false, false, false);

            string matchInfo = string.IsNullOrEmpty(_readySearchPattern)
                ? string.Empty
                : UniConfigLoc.F("match_count", total);
            if (_isSearching || (_searchDirty && !string.IsNullOrEmpty(_dataSearch)))
                matchInfo = UniConfigLoc.T("searching_tag");

            const float gap = 6f;
            const float rightPad = 4f;
            float leftNeed = MeasurePaginationInfoWidth(table, matchInfo, pageCount);
            // 本帧沿用上一帧的可用宽度，避免 Layout 和 Repaint 的按钮数量不一致。
            float budget = _pageNavBudget;
            if (budget < 1f)
                budget = 240f;
            Rect info = new(bar.x, bar.y, Mathf.Max(0f, Mathf.Min(leftNeed, bar.width)), bar.height);

            GUI.BeginGroup(info);
            float x = 6f;
            float h = info.height;
            x = DrawPaginationLabel(x, h, UniConfigLoc.F("page_info", table.items.Count, matchInfo));
            x += gap;
            x = DrawPaginationLabel(x, h, UniConfigLoc.T("page_size"));
            x += 4f;
            using (new EditorGUI.DisabledScope(!interactive))
            {
                EditorGUI.BeginChangeCheck();
                int edited = EditorGUI.DelayedIntField(new Rect(x, 0f, 52f, h), pageSize, EditorStyles.toolbarTextField);
                if (EditorGUI.EndChangeCheck())
                {
                    int firstRow = _dataPageIndex * pageSize;
                    UniConfigEditorSettings.instance.SetPageSize(table.moduleName, table.tableName, edited);
                    pageSize = GetPageSize(table);
                    _dataPageIndex = pageSize <= 0 ? 0 : firstRow / pageSize;
                    pageCount = total == 0
                        ? 1
                        : Mathf.Max(1, Mathf.CeilToInt(total / (float)pageSize));
                    if (_dataPageIndex >= pageCount)
                        _dataPageIndex = pageCount - 1;
                }
            }

            x += 52f + gap;
            DrawPaginationLabel(x, h, UniConfigLoc.F("page_index", _dataPageIndex + 1, pageCount));
            GUI.EndGroup();

            float arrowW = PageArrowWidth();
            Rect nextRect = new(bar.xMax - rightPad - arrowW, bar.y, arrowW, bar.height);
            GetPageNavLayout(pageCount, budget, out int head, out int tail, out bool ellipsis, out float navWidth);
            float leadWidth = Mathf.Max(0f, navWidth - arrowW);
            float leadX = nextRect.x - leadWidth;
            if (leadX < bar.x)
                leadX = bar.x;
            leadWidth = Mathf.Min(leadWidth, Mathf.Max(0f, nextRect.x - leadX));
            Rect lead = new(leadX, bar.y, leadWidth, bar.height);
            GUI.BeginGroup(lead);
            DrawPageNav(new Rect(0f, 0f, lead.width, lead.height), pageCount, head, tail, ellipsis, interactive);
            GUI.EndGroup();

            using (new EditorGUI.DisabledScope(!interactive || _dataPageIndex >= pageCount - 1))
            {
                if (GUI.Button(nextRect, ">", EditorStyles.toolbarButton))
                    SetDataPageIndex(_dataPageIndex + 1);
            }

            if (Event.current.type == EventType.Repaint && bar.width > 1f)
            {
                float nextBudget = bar.width - MeasurePaginationInfoWidth(table, matchInfo, pageCount) - gap - rightPad;
                _pageNavBudget = Mathf.Max(48f, nextBudget);
            }
        }

        private float MeasurePaginationInfoWidth(ConfigTable table, string matchInfo, int pageCount)
        {
            const float gap = 6f;
            float width = 6f;
            width += EditorStyles.miniLabel
                .CalcSize(new GUIContent(UniConfigLoc.F("page_info", table.items.Count, matchInfo))).x;
            width += gap;
            width += EditorStyles.miniLabel.CalcSize(new GUIContent(UniConfigLoc.T("page_size"))).x;
            width += 4f + 52f + gap;
            int shown = pageCount <= 0 ? 1 : Mathf.Clamp(_dataPageIndex + 1, 1, pageCount);
            width += EditorStyles.miniLabel
                .CalcSize(new GUIContent(UniConfigLoc.F("page_index", shown, pageCount))).x;
            return width;
        }

        private static float DrawPaginationLabel(float x, float height, string text)
        {
            float width = EditorStyles.miniLabel.CalcSize(new GUIContent(text ?? string.Empty)).x;
            GUI.Label(new Rect(x, 0f, width, height), text, EditorStyles.miniLabel);
            return x + width;
        }

        private static float PageArrowWidth()
        {
            return Mathf.Max(22f, EditorStyles.toolbarButton.CalcSize(new GUIContent("<")).x);
        }

        private static float PageEllipsisWidth()
        {
            return EditorStyles.miniLabel.CalcSize(new GUIContent("...")).x + 6f;
        }

        private static float PageNumberWidth(int pageNumber)
        {
            float width = EditorStyles.toolbarButton.CalcSize(new GUIContent(pageNumber.ToString())).x;
            return Mathf.Max(22f, width);
        }

        /// <summary>
        /// 页码尽量占满预算：放得下就全显示，否则左边从 1 起、右边收到末页，中间用 ...。
        /// head 是开头连续页数，tail 是末尾连续页数。
        /// </summary>
        private static void GetPageNavLayout(int pageCount, float budget, out int head, out int tail, out bool ellipsis,
            out float width)
        {
            if (pageCount < 1)
                pageCount = 1;
            head = 0;
            tail = 0;
            ellipsis = false;
            float arrowW = PageArrowWidth();
            width = arrowW * 2f;

            float allNumbers = 0f;
            for (int i = 1; i <= pageCount; i++)
                allNumbers += PageNumberWidth(i);
            if (width + allNumbers <= budget + 0.01f)
            {
                head = pageCount;
                width += allNumbers;
                return;
            }

            float ellipsisW = PageEllipsisWidth();
            float remain = Mathf.Max(0f, budget - width - ellipsisW);
            float used = 0f;
            while (head + tail < pageCount)
            {
                bool added = false;
                if (head + tail < pageCount)
                {
                    float w = PageNumberWidth(head + 1);
                    if (used + w <= remain + 0.01f)
                    {
                        used += w;
                        head++;
                        added = true;
                    }
                }

                if (head + tail < pageCount)
                {
                    float w = PageNumberWidth(pageCount - tail);
                    if (used + w <= remain + 0.01f)
                    {
                        used += w;
                        tail++;
                        added = true;
                    }
                }

                if (!added)
                    break;
            }

            if (head + tail >= pageCount)
            {
                head = pageCount;
                tail = 0;
                width += allNumbers;
                return;
            }

            if (tail <= 0 || head <= 0)
            {
                head = 0;
                tail = 0;
                used = 0f;
                float plain = Mathf.Max(0f, budget - width);
                while (head < pageCount)
                {
                    float w = PageNumberWidth(head + 1);
                    if (used + w > plain + 0.01f)
                        break;
                    used += w;
                    head++;
                }

                width += used;
                return;
            }

            ellipsis = true;
            width += used + ellipsisW;
        }

        private void DrawPageNav(Rect bar, int pageCount, int head, int tail, bool ellipsis, bool interactive)
        {
            if (pageCount < 1)
                pageCount = 1;
            float arrowW = PageArrowWidth();
            float x = 0f;
            using (new EditorGUI.DisabledScope(!interactive || _dataPageIndex <= 0))
            {
                if (GUI.Button(new Rect(x, 0f, arrowW, bar.height), "<", EditorStyles.toolbarButton))
                    SetDataPageIndex(_dataPageIndex - 1);
            }

            x += arrowW;
            using (new EditorGUI.DisabledScope(!interactive))
            {
                if (ellipsis)
                {
                    x = DrawPageNumberButtons(x, bar.height, 0, head - 1);
                    float ellipsisW = PageEllipsisWidth();
                    GUI.Label(new Rect(x, 0f, ellipsisW, bar.height), "...", EditorStyles.miniLabel);
                    x += ellipsisW;
                    x = DrawPageNumberButtons(x, bar.height, pageCount - tail, pageCount - 1);
                }
                else
                {
                    x = DrawPageNumberButtons(x, bar.height, 0, head - 1);
                }
            }
        }

        private float DrawPageNumberButtons(float x, float height, int first, int last)
        {
            for (int p = first; p <= last; p++)
            {
                float w = PageNumberWidth(p + 1);
                bool on = p == _dataPageIndex;
                if (GUI.Toggle(new Rect(x, 0f, w, height), on, (p + 1).ToString(), EditorStyles.toolbarButton) && !on)
                    SetDataPageIndex(p);
                x += w;
            }

            return x;
        }

        private static int GetPageSize(ConfigTable table)
        {
            if (table == null)
                return UniConfigEditorSettings.DefaultPageSize;
            return UniConfigEditorSettings.instance.GetPageSize(table.moduleName, table.tableName);
        }

        private void SetDataPageIndex(int pageIndex)
        {
            if (_dataPageIndex == pageIndex)
                return;
            _dataPageIndex = pageIndex;
            ClearGridFocus();
            PersistUiState();
        }

        private static void ClearGridFocus()
        {
            GUI.FocusControl(null);
            GUIUtility.keyboardControl = 0;
            GUIUtility.hotControl = 0;
        }

        private static GUIStyle _clippedToolbarTitle;

        private static GUIStyle ClippedToolbarTitle
        {
            get
            {
                if (_clippedToolbarTitle == null)
                {
                    _clippedToolbarTitle = new GUIStyle(EditorStyles.boldLabel)
                    {
                        clipping = TextClipping.Clip,
                        alignment = TextAnchor.MiddleLeft
                    };
                }

                return _clippedToolbarTitle;
            }
        }

        /// <summary>
        /// 按钮按自身宽度从右往左占位，标题只用剩余宽度，避免长标题把后面的按钮挤出窗口。
        /// </summary>
        private void DrawTableActionBar(ConfigTable table, string title)
        {
            const float barHeight = 20f;
            Rect bar = GUILayoutUtility.GetRect(0f, barHeight, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
                EditorStyles.toolbar.Draw(bar, GUIContent.none, false, false, false, false);

            float renameW = ToolbarButtonWidth(UniConfigLoc.T("rename"), true);
            float deleteW = ToolbarButtonWidth(UniConfigLoc.T("delete"), true);
            float saveW = ToolbarButtonWidth(UniConfigLoc.T("save"), true);
            float addFieldW = ToolbarButtonWidth(UniConfigLoc.T("add_field"), true);
            float remarkW = ToolbarButtonWidth(UniConfigLoc.T("remark.open"), true);
            float addRowW = ToolbarButtonWidth(UniConfigLoc.T("add_row"), true);
            float constraintW = ToolbarButtonWidth(UniConfigLoc.T("constraint.open"), true);
            float buttons = renameW + deleteW + saveW + addFieldW + addRowW + constraintW;
            if (!table.misc)
                buttons += remarkW;

            // GetRect 会被更宽的表格内容撑开，右端落在窗口外。按钮对齐窗口可见右缘。
            float visibleRight = position.width - 4f;
            float usable = Mathf.Max(0f, Mathf.Min(bar.xMax, visibleRight) - bar.x);
            float titleW = Mathf.Max(0f, usable - buttons);
            if (titleW > 0f)
            {
                GUI.Label(new Rect(bar.x + 6f, bar.y, Mathf.Max(0f, titleW - 8f), bar.height),
                    new GUIContent(title, title), ClippedToolbarTitle);
            }

            float x = bar.x + titleW;
            if (ToolbarButton(new Rect(x, bar.y, renameW, bar.height), UniConfigLoc.T("rename"),
                    UniConfigLoc.T("rename_table.tip"), "editicon.sml", "d_editicon.sml"))
                BeginRenameTable(table.moduleName, table.tableName);
            x += renameW;
            if (ToolbarButton(new Rect(x, bar.y, deleteW, bar.height), UniConfigLoc.T("delete"),
                    UniConfigLoc.T("delete_table.tip"), "TreeEditor.Trash", "d_TreeEditor.Trash"))
                DeleteSelectedTable();
            x += deleteW;

            using (new EditorGUI.DisabledScope(!table.dataLoaded || table.isLoading))
            {
                if (ToolbarButton(new Rect(x, bar.y, saveW, bar.height), UniConfigLoc.T("save"),
                        UniConfigLoc.T("save_table.tip"), "SaveActive", "d_SaveActive"))
                    TryAction(() =>
                    {
                        int removed = EditorConfigMgr.SaveTable(table);
                        _dirty = false;
                        _status = removed > 0
                            ? UniConfigLoc.F("status.saved_table_skip", table.moduleName, table.tableName, removed)
                            : UniConfigLoc.F("status.saved_table", table.moduleName, table.tableName);
                    });
                x += saveW;

                using (new EditorGUI.DisabledScope(table.misc))
                {
                    if (ToolbarButton(new Rect(x, bar.y, addFieldW, bar.height), UniConfigLoc.T("add_field"),
                            UniConfigLoc.T("add_field.tip"), "Toolbar Plus", "d_Toolbar Plus"))
                        AddField(table);
                }

                x += addFieldW;
                if (!table.misc)
                {
                    _showFieldRemarks = GUI.Toggle(new Rect(x, bar.y, remarkW, bar.height), _showFieldRemarks,
                        Content(UniConfigLoc.T("remark.open"), UniConfigLoc.T("remark.open.tip"), "TextAsset Icon",
                            "d_TextAsset Icon"), EditorStyles.toolbarButton);
                    x += remarkW;
                }

                if (ToolbarButton(new Rect(x, bar.y, addRowW, bar.height), UniConfigLoc.T("add_row"),
                        UniConfigLoc.T("add_row.tip"), "Toolbar Plus", "d_Toolbar Plus"))
                {
                    _history.Break();
                    ConfigItem item = new();
                    foreach (ConfigField field in table.fields)
                        item.SetValue(field.name, FieldUtils.GetDefaultCellString(field));
                    if (table.misc)
                        item.SetValue(MiscTableSchema.TypeField,
                            MiscTableSchema.FormatType(new ConfigField(MiscTableSchema.ValueField,
                                SupportableFieldType.Int32)));
                    table.items.Add(item);
                    table.cachedRowCount = table.items.Count;
                    EditorConfigMgr.EnsureAutoRowId(table);
                    ConstraintEvaluator.RecalculateRowFormulas(table, table.items.Count - 1);
                    _dataPageIndex = Mathf.Max(0, (table.items.Count - 1) / GetPageSize(table));
                    _dirty = true;
                    MarkSearchDirty();
                }

                x += addRowW;
                using (new EditorGUI.DisabledScope(table.misc))
                {
                    if (ToolbarButton(new Rect(x, bar.y, constraintW, bar.height), UniConfigLoc.T("constraint.open"),
                            UniConfigLoc.T("constraint.open.tip"), "FilterByType", "d_FilterByType"))
                        ConstraintEditorWindow.Open(table);
                }
            }
        }

        private void DrawDataToolbar(ConfigModule module, ConfigTable table)
        {
            if (table != null && table.misc && table.dataLoaded && MiscTableSchema.EnsureColumns(table))
                _dirty = true;

            string exportClass = string.IsNullOrEmpty(table.mapCsharpTypeFullName)
                ? UniConfigLoc.T("not_exported")
                : table.mapCsharpTypeFullName;
            string idText = table.tableId > 0 ? table.tableId.ToString() : "-";
            string title =
                $"{module.moduleName}/{table.tableName} (Id={idText}, {UniConfigLoc.T("export_type")}: {exportClass})";
            DrawTableActionBar(table, title);

            // 左：搜索；右：删行/删列
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            EditorGUI.BeginChangeCheck();
            _dataSearch = EditorGUILayout.TextField(_dataSearch ?? string.Empty, EditorStyles.toolbarSearchField,
                GUILayout.MinWidth(80), GUILayout.Width(140));
            bool searchTextChanged = EditorGUI.EndChangeCheck();

            EditorGUI.BeginChangeCheck();
            DrawColumnMaskField(UniConfigLoc.T("search_cols"), table, _searchColumns, true);
            bool searchColumnsChanged = EditorGUI.EndChangeCheck();
            if (DrawColumnMaskField(UniConfigLoc.T("visible_cols"), table, _visibleColumns, true))
                SaveVisibleColumns(table);

            bool showColorTag = UniConfigEditorSettings.instance.GetShowColorTag(table.moduleName, table.tableName);
            bool showColorTagNext = GUILayout.Toggle(showColorTag, UniConfigLoc.T("color_tag.show"),
                EditorStyles.toolbarButton, GUILayout.Width(UniConfigLoc.IsChinese ? 40 : 52));
            if (showColorTagNext != showColorTag)
                UniConfigEditorSettings.instance.SetShowColorTag(table.moduleName, table.tableName, showColorTagNext);

            bool showRowReorder = UniConfigEditorSettings.instance.GetShowRowReorder(table.moduleName, table.tableName);
            bool showRowReorderNext = GUILayout.Toggle(showRowReorder, UniConfigLoc.T("row.reorder"),
                EditorStyles.toolbarButton, GUILayout.Width(UniConfigLoc.IsChinese ? 40 : 64));
            if (showRowReorderNext != showRowReorder)
                UniConfigEditorSettings.instance.SetShowRowReorder(table.moduleName, table.tableName,
                    showRowReorderNext);

            bool showRowDelete = UniConfigEditorSettings.instance.GetShowRowDelete(table.moduleName, table.tableName);
            bool showRowDeleteNext = GUILayout.Toggle(showRowDelete, UniConfigLoc.T("delete_row"),
                EditorStyles.toolbarButton, GUILayout.Width(UniConfigLoc.IsChinese ? 40 : 64));
            if (showRowDeleteNext != showRowDelete)
                UniConfigEditorSettings.instance.SetShowRowDelete(table.moduleName, table.tableName, showRowDeleteNext);

            bool pinHeader = UniConfigEditorSettings.instance.GetPinHeader(table.moduleName, table.tableName);
            bool pinHeaderNext = GUILayout.Toggle(pinHeader,
                Content(UniConfigLoc.T("header.pin"), UniConfigLoc.T("header.pin.tip")),
                EditorStyles.toolbarButton,
                GUILayout.Width(ToolbarButtonWidth(UniConfigLoc.T("header.pin"), false)));
            if (pinHeaderNext != pinHeader)
            {
                UniConfigEditorSettings.instance.SetPinHeader(table.moduleName, table.tableName, pinHeaderNext);
                _virtualRowFirst = -1;
                _virtualRowLast = -1;
                _virtualScrollY = float.NaN;
            }

            if (searchTextChanged || searchColumnsChanged)
                MarkSearchDirty();

            GUILayout.Space(6);
            using (new EditorGUI.DisabledScope(table.misc))
            {
                DrawColumnMaskField(null, table, _columnsToDelete, false);
                if (ToolbarButton(UniConfigLoc.T("delete_col"), UniConfigLoc.T("delete_col.tip"), "TreeEditor.Trash",
                        "d_TreeEditor.Trash"))
                    DeleteSelectedColumns(table);
            }

            EditorGUILayout.EndHorizontal();
            DrawFieldRemarkPanel(table);
        }

        private void DrawFieldRemarkPanel(ConfigTable table)
        {
            if (table == null || table.misc || !_showFieldRemarks)
                return;
            if (table.fields == null || table.fields.Count == 0)
            {
                EditorGUILayout.HelpBox(UniConfigLoc.T("no_fields"), MessageType.Info);
                return;
            }

            _remarkFieldIndex = Mathf.Clamp(_remarkFieldIndex, 0, table.fields.Count - 1);
            EditorGUILayout.BeginHorizontal(GUILayout.Height(148f));
            _remarkListScroll = EditorGUILayout.BeginScrollView(_remarkListScroll, GUILayout.Width(180f));
            int pendingIndex = -1;
            for (int i = 0; i < table.fields.Count; i++)
            {
                bool selected = i == _remarkFieldIndex;
                Color prev = GUI.backgroundColor;
                if (selected)
                    GUI.backgroundColor = new Color(0.55f, 0.75f, 1f);
                if (GUILayout.Button(table.fields[i].name, EditorStyles.miniButton))
                    pendingIndex = i;
                GUI.backgroundColor = prev;
            }

            EditorGUILayout.EndScrollView();

            // 先把输入框画在当前字段上，焦点丢失时才能把文本写回这个字段，再切换选中项。
            ConfigField field = table.fields[_remarkFieldIndex];
            GUI.SetNextControlName(FieldRemarkControl(_remarkFieldIndex));
            EditorGUI.BeginChangeCheck();
            string next = EditorGUILayout.TextArea(field.remark ?? string.Empty, GUILayout.ExpandHeight(true));
            if (EditorGUI.EndChangeCheck())
            {
                field.remark = next ?? string.Empty;
                _dirty = true;
            }

            if (pendingIndex >= 0 && pendingIndex != _remarkFieldIndex)
            {
                _remarkFieldIndex = pendingIndex;
                GUI.FocusControl(null);
                GUIUtility.keyboardControl = 0;
                Repaint();
            }

            EditorGUILayout.EndHorizontal();
        }

        private static string FieldRemarkControl(int fieldIndex)
        {
            return "UniConfigFieldRemark_" + fieldIndex;
        }

        private void DeleteRowByIndex(ConfigTable table, int oneBasedIndex)
        {
            if (table.items == null || table.items.Count == 0)
            {
                EditorUtility.DisplayDialog(UniConfigLoc.T("delete_row.title"), UniConfigLoc.T("delete_row.empty"),
                    UniConfigLoc.T("ok"));
                return;
            }

            if (oneBasedIndex < 1 || oneBasedIndex > table.items.Count)
            {
                EditorUtility.DisplayDialog(UniConfigLoc.T("delete_row.title"),
                    UniConfigLoc.F("delete_row.invalid", table.items.Count), UniConfigLoc.T("ok"));
                return;
            }

            int index = oneBasedIndex - 1;
            _history.RecordRowDeleted(table, index, table.items[index], UniConfigLoc.T("edit.delete_row"));
            table.items.RemoveAt(index);
            table.cachedRowCount = table.items.Count;
            EditorConfigMgr.EnsureAutoRowId(table);
            _dirty = true;
            _status = UniConfigLoc.F("status.row_deleted", oneBasedIndex);
            GUI.FocusControl(null);
            MarkSearchDirty();

            int pageSize = GetPageSize(table);
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(table.items.Count / (float)pageSize));
            if (_dataPageIndex >= pageCount)
                _dataPageIndex = pageCount - 1;
        }

        private void DeleteSelectedColumns(ConfigTable table)
        {
            if (table != null && table.misc)
                return;
            if (_columnsToDelete.Count == 0)
            {
                EditorUtility.DisplayDialog(UniConfigLoc.T("delete_col.title"),
                    UniConfigLoc.T("delete_col.need_select"), UniConfigLoc.T("ok"));
                return;
            }

            List<string> names = _columnsToDelete.Where(n => table.GetFieldIndex(n) >= 0).ToList();
            bool blockedAutoId = names.RemoveAll(n => UniConfigEditorSettings.instance.IsAutoRowIdField(n)) > 0;
            if (names.Count == 0)
            {
                EditorUtility.DisplayDialog(UniConfigLoc.T("delete_col.title"),
                    UniConfigLoc.T(blockedAutoId ? "delete_col.id_locked" : "delete_col.none"),
                    UniConfigLoc.T("ok"));
                return;
            }

            string preview = string.Join(", ", names);
            string message = UniConfigLoc.F("delete_col.confirm", names.Count, preview);
            List<string> constrained = new();
            foreach (string name in names)
            {
                if (ConstraintEvaluator.FieldHasConstraint(table, name))
                    constrained.Add(name);
            }

            if (constrained.Count > 0)
                message += "\n\n" + UniConfigLoc.F("delete_col.constraints", string.Join(", ", constrained));
            if (!EditorUtility.DisplayDialog(UniConfigLoc.T("delete_col.title"),
                    message,
                    UniConfigLoc.T("delete"), UniConfigLoc.T("cancel")))
                return;

            DeleteTrackedColumns(table, names);
        }

        /// <summary>
        /// 使用 Unity 原生 MaskField 做列多选。单独标签 + 无 toolbar 样式，避免下拉失效。
        /// </summary>
        private static bool DrawColumnMaskField(string label, ConfigTable table, HashSet<string> selected,
            bool defaultSelectAllAsEverything)
        {
            if (!string.IsNullOrEmpty(label))
                GUILayout.Label(label, GUILayout.Width(UniConfigLoc.IsChinese ? 44 : 72));

            if (table.fields == null || table.fields.Count == 0)
            {
                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.MaskField(0, new[] { UniConfigLoc.T("no_fields") }, GUILayout.Width(110));
                EditorGUI.EndDisabledGroup();
                return false;
            }

            string[] columnNames = new string[table.fields.Count];
            for (int i = 0; i < table.fields.Count; i++)
                columnNames[i] = table.misc && table.fields[i].name == MiscTableSchema.RemarkField
                    ? UniConfigLoc.T("remark")
                    : table.fields[i].name;

            int mask = BuildColumnMask(table, selected, defaultSelectAllAsEverything);
            EditorGUI.BeginChangeCheck();
            // 不用 EditorStyles.toolbarPopup：该样式会导致 MaskField 下拉异常
            int newMask = EditorGUILayout.MaskField(mask, columnNames, GUILayout.Width(110));
            if (!EditorGUI.EndChangeCheck())
                return false;
            ApplyColumnMask(table, selected, newMask);
            return true;
        }

        private void DrawSpreadsheetHeadersOnly(ConfigTable table, Rect area)
        {
            EnsureItemFields(table);
            List<int> visibleFieldIndices = GetVisibleFieldIndices(table);
            float gridHeight = HeaderRowHeight + RowHeight + OpsRowHeight + 8;
            float headerH = Mathf.Min(gridHeight + 8f, Mathf.Max(0f, area.height));
            Rect view = ClampGridView(table, new Rect(area.x, area.y, area.width, headerH));
            RememberGridViewWidth(view);
            RememberHeaderDragViewport(view);
            UpdateMiscRemarkWidth(table, visibleFieldIndices, false);
            float gridWidth = GetSpreadsheetContentWidth(table, visibleFieldIndices);
            _gridScroll = GUI.BeginScrollView(view, _gridScroll, new Rect(0f, 0f, gridWidth, gridHeight));
            DrawSpreadsheetHeaderBlock(table, visibleFieldIndices, 0f, 0f, out _, out _);
            GUI.EndScrollView();

            if (area.height > headerH + 48f)
            {
                int dots = (int)(EditorApplication.timeSinceStartup * 3d) % 4;
                EditorGUI.HelpBox(
                    new Rect(area.x + 8f, area.y + headerH + 8f, Mathf.Max(0f, area.width - 16f), 40f),
                    UniConfigLoc.F("searching_help", new string('.', dots)),
                    MessageType.Info);
            }
        }

        private void DrawSpreadsheet(ConfigTable table, Rect gridRect)
        {
            EnsureItemFields(table);
            List<int> visibleFieldIndices = GetVisibleFieldIndices(table);
            if (visibleFieldIndices.Count == 0 && table.fields.Count > 0 && gridRect.height > 8f)
            {
                float warnH = Mathf.Min(40f, gridRect.height);
                EditorGUI.HelpBox(new Rect(gridRect.x, gridRect.y, gridRect.width, warnH),
                    UniConfigLoc.T("no_visible_cols"), MessageType.Warning);
                gridRect.y += warnH;
                gridRect.height -= warnH;
            }

            List<int> matched = _displayRowIndices ?? new List<int>();
            int pageSize = GetPageSize(table);
            int pageCount = matched.Count == 0
                ? 1
                : Mathf.Max(1, Mathf.CeilToInt(matched.Count / (float)pageSize));
            if (_dataPageIndex >= pageCount) _dataPageIndex = pageCount - 1;
            if (_dataPageIndex < 0) _dataPageIndex = 0;
            int pageStart = _dataPageIndex * pageSize;
            int pageEnd = Mathf.Min(pageStart + pageSize, matched.Count);
            int visibleRows = Mathf.Max(0, pageEnd - pageStart);

            const float headerBlock = HeaderRowHeight + RowHeight + OpsRowHeight;
            float rowsContentHeight = Mathf.Max(1f, visibleRows * RowHeight + 4f);
            bool pinHeader = UniConfigEditorSettings.instance.GetPinHeader(table.moduleName, table.tableName);
            float scrollContentHeight = pinHeader ? rowsContentHeight : headerBlock + rowsContentHeight;

            Rect view = ClampGridView(table, gridRect);
            if (view.xMax > position.width)
                view.xMax = Mathf.Max(view.x, position.width);
            float measuredHeight = _gridViewHeight;
            float outerHeight = view.height > 1f ? view.height : measuredHeight;
            float scrollViewport = pinHeader ? Mathf.Max(0f, outerHeight - headerBlock) : outerHeight;
            bool reserveVerticalScrollbar = scrollViewport > 1f && scrollContentHeight > scrollViewport + 1f;
            RememberGridViewWidth(view);
            UpdateMiscRemarkWidth(table, visibleFieldIndices, reserveVerticalScrollbar);
            float gridWidth = GetSpreadsheetContentWidth(table, visibleFieldIndices);
            Rect gridView = view;
            bool needHScroll = false;
            if (reserveVerticalScrollbar)
            {
                float barWidth = VerticalBarThickness();
                gridView.width = Mathf.Max(0f, view.width - barWidth);
                needHScroll = gridWidth > gridView.width + 1f;
                float barHeight = scrollViewport;
                if (needHScroll)
                    barHeight = Mathf.Max(0f, barHeight - HorizontalBarThickness());
                float barY = pinHeader ? view.y + headerBlock : view.y;
                Rect verticalBar = new(gridView.xMax, barY, barWidth, barHeight);
                _gridScroll.y = GUI.VerticalScrollbar(verticalBar, _gridScroll.y, barHeight, 0f, scrollContentHeight);
            }
            else
            {
                needHScroll = gridWidth > gridView.width + 1f;
            }

            RememberHeaderDragViewport(gridView);
            bool columnOpsChanged = false;
            Rect scrollView;
            float rowsTop;
            if (pinHeader)
            {
                Rect headerView = new(gridView.x, view.y, gridView.width, headerBlock);
                scrollView = new Rect(gridView.x, view.y + headerBlock, gridView.width, scrollViewport);
                if (Event.current.type == EventType.ScrollWheel && headerView.Contains(Event.current.mousePosition))
                {
                    float visibleBody = scrollViewport - (needHScroll ? HorizontalBarThickness() : 0f);
                    float maxScroll = Mathf.Max(0f, rowsContentHeight - Mathf.Max(0f, visibleBody));
                    _gridScroll.y = Mathf.Clamp(_gridScroll.y + Event.current.delta.y * 20f, 0f, maxScroll);
                    Event.current.Use();
                }

                GUI.BeginGroup(headerView);
                EditorGUI.DrawRect(new Rect(0f, 0f, headerView.width, headerBlock), HeaderBg);
                DrawSpreadsheetHeaderBlock(table, visibleFieldIndices, -_gridScroll.x, 0f, out _, out columnOpsChanged);
                GUI.EndGroup();
                rowsTop = 0f;
            }
            else
            {
                float viewHeight = scrollViewport > 1f ? scrollViewport : view.height;
                scrollView = new Rect(gridView.x, view.y, gridView.width, viewHeight);
                rowsTop = headerBlock;
            }

            RememberRowDragViewport(scrollView);
            Rect contentRect = new(0f, 0f, gridWidth, scrollContentHeight);
            _gridScroll = reserveVerticalScrollbar
                ? GUI.BeginScrollView(scrollView, _gridScroll, contentRect, false, false,
                    GUI.skin.horizontalScrollbar, GUIStyle.none)
                : GUI.BeginScrollView(scrollView, _gridScroll, contentRect);

            const float x0 = 0f;
            if (!pinHeader)
                DrawSpreadsheetHeaderBlock(table, visibleFieldIndices, x0, 0f, out _, out columnOpsChanged);
            GetVirtualRowRange(scrollView, gridWidth, rowsTop, visibleRows, out int firstLocal, out int lastLocal);
            float y = rowsTop;

            if (Event.current.type == EventType.Repaint)
                _rowDragSlots.Clear();
            if (!columnOpsChanged && lastLocal >= firstLocal)
            {
                bool highlight = !string.IsNullOrEmpty(_readySearchPattern);
                bool showColorTag = ShowColorTag(table);
                bool rowMoved = false;
                y = rowsTop + firstLocal * RowHeight;
                for (int local = firstLocal; local <= lastLocal && !rowMoved; local++)
                {
                    int i = pageStart + local;
                    int row = matched[i];
                    if (row < 0 || row >= table.items.Count)
                    {
                        y += RowHeight;
                        continue;
                    }

                    ConfigItem item = table.items[row];
                    bool even = local % 2 == 0;
                    Color rowBg = highlight ? RowMatch : even ? RowEven : RowOdd;

                    float x = x0;
                    if (showColorTag)
                    {
                        Rect tagRect = new(x, y, ColorTagColWidth, RowHeight);
                        DrawCellBackground(tagRect, rowBg, true);
                        if (DrawColorTagCell(tagRect, item))
                            _dirty = true;
                        x += ColorTagColWidth;
                    }

                    float indexWidth = IndexColumnWidth(table);
                    Rect indexRect = new(x, y, indexWidth, RowHeight);
                    Rect numberRect = new(indexRect.x, indexRect.y, IndexColWidth, RowHeight);
                    Color numberBg = IsRowDragSource(table, row)
                        ? (_rowDragActive ? HeaderDragBg : HeaderPressBg)
                        : rowBg;
                    DrawCellBackground(numberRect, numberBg, true);
                    if (indexWidth - IndexColWidth > 0.5f)
                        DrawCellBackground(
                            new Rect(numberRect.xMax, indexRect.y, indexWidth - IndexColWidth, RowHeight), rowBg,
                            true);
                    EditorGUIUtility.AddCursorRect(numberRect, MouseCursor.MoveArrow);
                    HandleRowDragPress(table, row, numberRect);
                    RememberRowDragSlot(row, numberRect);
                    DrawRowDropLine(x0, y, gridWidth, row, table.items.Count);
                    GUI.Label(numberRect, (row + 1).ToString(), _headerStyle);
                    float actionX = indexRect.x + IndexColWidth;
                    if (ShowRowReorder(table))
                    {
                        if (DrawRowMoveButtons(table, row, new Rect(actionX, indexRect.y, RowReorderWidth, RowHeight)))
                            rowMoved = true;
                        actionX += RowReorderWidth;
                    }

                    if (!rowMoved && ShowRowDelete(table) &&
                        DrawRowDeleteButton(table, row, new Rect(actionX, indexRect.y, RowDeleteWidth, RowHeight)))
                        rowMoved = true;

                    x += indexWidth;
                    foreach (int fi in visibleFieldIndices)
                    {
                        ConfigField field = table.fields[fi];
                        float colWidth = ColumnWidth(table, field);
                        Rect cell = new(x, y, colWidth, RowHeight);
                        bool fkError = table.IsFkCellViolation(row, field.name) ||
                                       table.IsRangeCellViolation(row, field.name);
                        bool formulaLocked = ConstraintEvaluator.IsFormulaField(table, field.name);
                        bool autoRowId = UniConfigEditorSettings.instance.IsAutoRowIdField(field.name);
                        double rangeMin = 0;
                        double rangeMax = 0;
                        bool rangeCell = !formulaLocked && !autoRowId && !field.IsEnum &&
                                         ConstraintEvaluator.TryGetRange(table, field, out rangeMin, out rangeMax);
                        bool plainScalar = !formulaLocked && !autoRowId && !field.IsEnum && !rangeCell &&
                                           ConstraintEvaluator.IsScalarNumeric(field.type, out _);
                        bool numericError = plainScalar &&
                                            NumericExpression.ShouldTint(
                                                item.GetValue(field.name),
                                                field.type,
                                                string.Equals(GUI.GetNameOfFocusedControl(),
                                                    CellControlName(row, field.name), StringComparison.Ordinal));
                        DrawCellBackground(cell, fkError || numericError ? FkErrorCell : rowBg, true);
                        Rect fieldRect = Inset(cell, 1);
                        GUI.SetNextControlName(CellControlName(row, field.name));
                        if (table.misc && DrawMiscSpecialCell(fieldRect, table, row, field, item))
                        {
                            x += colWidth;
                            continue;
                        }

                        if (formulaLocked || autoRowId)
                        {
                            // 公式字段、自动行号只读
                            EditorGUI.BeginDisabledGroup(true);
                            EditorGUI.TextField(fieldRect, item.GetValue(field.name), _cellStyle);
                            EditorGUI.EndDisabledGroup();
                        }
                        else if (field.IsEnum)
                        {
                            if (!DrawEnumCell(fieldRect, table, row, field, item))
                            {
                                x += colWidth;
                                continue;
                            }
                        }
                        else if (rangeCell)
                        {
                            if (DrawRangeCell(fieldRect, table, row, field, item, rangeMin, rangeMax))
                                _dirty = true;
                        }
                        else if (field.type == SupportableFieldType.Range)
                        {
                            DrawExtensionRangeCell(fieldRect, table, row, field, item);
                        }
                        else if (DrawPaletteOrCurveCell(fieldRect, table, row, field, item))
                        {
                        }
                        else if (plainScalar)
                        {
                            string control = CellControlName(row, field.name);
                            Color prevBg = GUI.backgroundColor;
                            if (numericError)
                                GUI.backgroundColor = FkErrorCell;
                            EditorGUI.BeginChangeCheck();
                            string value = EditorGUI.TextField(fieldRect, item.GetValue(field.name), _cellStyle);
                            if (EditorGUI.EndChangeCheck())
                                AssignCell(table, row, field.name, value, CellControlName(row, field.name), true);

                            GUI.backgroundColor = prevBg;
                            if (string.Equals(GUI.GetNameOfFocusedControl(), control, StringComparison.Ordinal))
                                NoteNumericEdit(control, table, row, field.name, field.type, fieldRect);
                        }
                        else
                        {
                            EditorGUI.BeginChangeCheck();
                            string value = EditorGUI.TextField(fieldRect, item.GetValue(field.name), _cellStyle);
                            if (EditorGUI.EndChangeCheck())
                                AssignCell(table, row, field.name, value, CellControlName(row, field.name), true);
                        }

                        // 在输入框之上画完整红框，对齐 TextField 区域（与选中高亮一致）
                        if (fkError || numericError)
                            DrawRectBorder(fieldRect, FkErrorBorder, 2f);

                        x += colWidth;
                    }

                    y += RowHeight;
                }
            }

            GUI.EndScrollView();
        }

        /// <summary>
        /// 表格可滚动内容宽度（列总和 + 右缘留白）。滚动条由 <see cref="GUI.BeginScrollView"/> 单独占用视口，不再计入内容宽。
        /// </summary>
        private float ColumnWidth(ConfigTable table, ConfigField field)
        {
            float min = MinColumnWidth(table, field);
            if (IsResizingColumn(table, field))
                return Mathf.Max(min, _resizeLiveWidth);

            float saved = table == null || field == null
                ? 0f
                : UniConfigEditorSettings.instance.GetColumnWidth(table.moduleName, table.tableName, field.name);
            if (saved > 0f)
                return Mathf.Max(min, saved);

            if (table != null && table.misc && field != null && field.name == MiscTableSchema.RemarkField)
                return Mathf.Max(min, _miscRemarkWidth);
            return min;
        }

        /// <summary>不能比现在的列宽更窄：普通列 110，杂项名字列 1.5 倍，备注列 220。</summary>
        private float MinColumnWidth(ConfigTable table, ConfigField field)
        {
            if (table != null && table.misc && field != null)
            {
                if (field.name == MiscTableSchema.RemarkField)
                    return RemarkColMinWidth;
                if (field.name == MiscTableSchema.NameField)
                    return ColWidth * MiscNameColWidthScale;
            }

            if (field != null && field.type == SupportableFieldType.Range)
                return 168f;

            return ColWidth;
        }

        private bool IsResizingColumn(ConfigTable table, ConfigField field)
        {
            return table != null && field != null &&
                   !string.IsNullOrEmpty(_resizeFieldName) &&
                   string.Equals(_resizeModule, table.moduleName, StringComparison.Ordinal) &&
                   string.Equals(_resizeTable, table.tableName, StringComparison.Ordinal) &&
                   string.Equals(_resizeFieldName, field.name, StringComparison.Ordinal);
        }

        /// <summary>
        /// 必须和按下时处于同一个表头分组里读取鼠标。窗口根部的坐标会多出左侧树的宽度，列会在按下的瞬间变宽。
        /// </summary>
        private void TrackColumnResize(Event e)
        {
            if (e == null || string.IsNullOrEmpty(_resizeFieldName))
                return;

            if (e.type == EventType.MouseDrag && e.button == 0)
            {
                _resizeLiveWidth = Mathf.Max(_resizeMin, _resizeStartWidth + e.mousePosition.x - _resizeStartMouseX);
                e.Use();
                Repaint();
                return;
            }

            if (e.type != EventType.MouseUp || e.button != 0)
                return;

            _resizeLiveWidth = Mathf.Max(_resizeMin, _resizeStartWidth + e.mousePosition.x - _resizeStartMouseX);
            CommitColumnResize();
            e.Use();
            Repaint();
        }

        private void FinishColumnResizeIfReleased(Event e)
        {
            if (e == null || e.type != EventType.MouseUp || e.button != 0 || string.IsNullOrEmpty(_resizeFieldName))
                return;
            CommitColumnResize();
            e.Use();
            Repaint();
        }

        private void CommitColumnResize()
        {
            UniConfigEditorSettings.instance.SetColumnWidth(
                _resizeModule, _resizeTable, _resizeFieldName, _resizeLiveWidth, _resizeMin);
            if (GUIUtility.hotControl == _resizeControlId)
                GUIUtility.hotControl = 0;
            _resizeFieldName = null;
            _resizeControlId = 0;
        }

        private void DrawColumnResizeHandle(Rect headerCell, ConfigTable table, ConfigField field)
        {
            float block = HeaderRowHeight + RowHeight + OpsRowHeight;
            Rect handle = new(headerCell.xMax - ColumnResizeHandle * 0.5f, headerCell.y, ColumnResizeHandle, block);
            EditorGUIUtility.AddCursorRect(handle, MouseCursor.ResizeHorizontal);
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !handle.Contains(e.mousePosition))
                return;

            _resizeModule = table.moduleName;
            _resizeTable = table.tableName;
            _resizeFieldName = field.name;
            _resizeMin = MinColumnWidth(table, field);
            _resizeStartWidth = headerCell.width;
            _resizeStartMouseX = e.mousePosition.x;
            _resizeLiveWidth = _resizeStartWidth;
            _resizeControlId = GUIUtility.GetControlID(FocusType.Passive);
            GUIUtility.hotControl = _resizeControlId;
            e.Use();
        }

        /// <summary>
        /// 杂项表的布局矩形经常比窗口宽，减在内容上的留白会被裁到窗口外。
        /// 只把杂项表视口右缘收到窗口可见边内侧，其它表保持原宽度。
        /// </summary>
        private Rect ClampGridView(ConfigTable table, Rect view)
        {
            if (table == null || !table.misc || view.width <= 1f)
                return view;

            float visibleRight = position.width;
            float viewWidth = EditorGUIUtility.currentViewWidth;
            if (viewWidth > 1f)
                visibleRight = Mathf.Min(visibleRight, viewWidth);

            float right = visibleRight - RemarkEdgeMargin;
            if (view.xMax > right)
                view.xMax = Mathf.Max(view.x, right);
            return view;
        }

        private void RememberGridViewWidth(Rect view)
        {
            if (Event.current.type == EventType.Layout || view.width <= 1f)
                return;
            _gridViewWidth = view.width;
            if (view.height > 1f)
                _gridViewHeight = view.height;
        }

        /// <summary>
        /// 只画滚动视口里的行。行范围只在 Layout 更新，同一帧里的后续事件沿用它。
        /// 正在编辑单元格时保持这批行不变，避免控件序号随滚动变化把输入写到别的格子。
        /// </summary>
        private void GetVirtualRowRange(Rect view, float gridWidth, float rowsTop, int rowCount, out int first,
            out int last)
        {
            first = 0;
            last = rowCount - 1;
            if (rowCount <= 0)
            {
                last = -1;
                _virtualRowFirst = 0;
                _virtualRowLast = -1;
                return;
            }

            bool cacheValid = _virtualRowLast >= _virtualRowFirst && _virtualRowFirst >= 0 &&
                               _virtualRowFirst < rowCount;
            bool layout = Event.current.type == EventType.Layout;
            bool scrollMatches = !float.IsNaN(_virtualScrollY) && Mathf.Abs(_gridScroll.y - _virtualScrollY) <= 0.5f;
            // 滚动条或滚轮已经改了位置时，不再钉住旧行，否则拖动滚动条只会露出空白。
            if (cacheValid && (!layout || (IsEditingVirtualCell() && scrollMatches)))
            {
                first = _virtualRowFirst;
                last = Mathf.Min(_virtualRowLast, rowCount - 1);
                return;
            }

            if (!layout)
                return;

            float viewHeight = view.height > 1f ? view.height : _gridViewHeight;
            if (viewHeight <= 1f)
                return;

            if (gridWidth > view.width + 1f)
            {
                viewHeight = Mathf.Max(RowHeight, viewHeight - HorizontalBarThickness());
            }

            float top = _gridScroll.y;
            float bottom = top + viewHeight;
            first = Mathf.FloorToInt((top - rowsTop) / RowHeight) - VirtualRowOverscan;
            last = Mathf.CeilToInt((bottom - rowsTop) / RowHeight) + VirtualRowOverscan;
            if (first < 0)
                first = 0;
            if (last >= rowCount)
                last = rowCount - 1;
            if (last < first)
                last = first;
            _virtualRowFirst = first;
            _virtualRowLast = last;
            _virtualScrollY = _gridScroll.y;
        }

        private static float _verticalBarThickness = 14f;
        private static float _horizontalBarThickness = 14f;

        private static float VerticalBarThickness()
        {
            // 右键菜单回调不在 OnGUI 里，这时不能读 GUI.skin。
            if (Event.current == null)
                return _verticalBarThickness;

            float width = GUI.skin.verticalScrollbar.fixedWidth;
            _verticalBarThickness = width >= 12f ? width : 14f;
            return _verticalBarThickness;
        }

        private static float HorizontalBarThickness()
        {
            if (Event.current == null)
                return _horizontalBarThickness;

            float height = GUI.skin.horizontalScrollbar.fixedHeight;
            _horizontalBarThickness = height >= 8f ? height : 14f;
            return _horizontalBarThickness;
        }

        private static bool IsEditingVirtualCell()
        {
            string focused = GUI.GetNameOfFocusedControl();
            return !string.IsNullOrEmpty(focused) &&
                   (focused.StartsWith("UniConfigCell_") || focused.StartsWith("UniConfigRange_"));
        }

        private static string CellControlName(int row, string fieldName)
        {
            return "UniConfigCell_" + row + "_" + fieldName;
        }

        /// <summary>
        /// 杂项表备注列吃掉视口里其它列剩下的宽度。右缘留白在视口外面，由 <see cref="ClampGridView"/> 留出。
        /// </summary>
        private void UpdateMiscRemarkWidth(ConfigTable table, List<int> visibleFieldIndices,
            bool reserveVerticalScrollbar)
        {
            _miscRemarkWidth = RemarkColMinWidth;
            if (table == null || !table.misc || visibleFieldIndices == null || _gridViewWidth <= 1f)
                return;

            float others = IndexColumnWidth(table) + (ShowColorTag(table) ? ColorTagColWidth : 0f);
            for (int i = 0; i < visibleFieldIndices.Count; i++)
            {
                int fi = visibleFieldIndices[i];
                if (fi < 0 || fi >= table.fields.Count)
                    continue;
                if (table.fields[fi].name == MiscTableSchema.RemarkField)
                    continue;
                others += ColumnWidth(table, table.fields[fi]);
            }

            float inner = _gridViewWidth - GridScrollPadX;
            if (reserveVerticalScrollbar)
            {
                inner -= VerticalBarThickness();
            }

            _miscRemarkWidth = Mathf.Max(RemarkColMinWidth, inner - others);
        }

        private float GetSpreadsheetContentWidth(ConfigTable table, List<int> visibleFieldIndices)
        {
            float width = IndexColumnWidth(table) + (ShowColorTag(table) ? ColorTagColWidth : 0f);
            if (visibleFieldIndices != null && table?.fields != null)
            {
                for (int i = 0; i < visibleFieldIndices.Count; i++)
                {
                    int fi = visibleFieldIndices[i];
                    if (fi >= 0 && fi < table.fields.Count)
                        width += ColumnWidth(table, table.fields[fi]);
                }
            }

            return width + GridScrollPadX;
        }

        private static float IndexColumnWidth(ConfigTable table)
        {
            float width = IndexColWidth;
            if (ShowRowReorder(table))
                width += RowReorderWidth;
            if (ShowRowDelete(table))
                width += RowDeleteWidth;
            return width;
        }

        private static bool ShowRowReorder(ConfigTable table)
        {
            return table != null &&
                   UniConfigEditorSettings.instance.GetShowRowReorder(table.moduleName, table.tableName);
        }

        private static bool ShowRowDelete(ConfigTable table)
        {
            return table != null &&
                   UniConfigEditorSettings.instance.GetShowRowDelete(table.moduleName, table.tableName);
        }

        private static bool ShowColorTag(ConfigTable table)
        {
            return table != null &&
                   UniConfigEditorSettings.instance.GetShowColorTag(table.moduleName, table.tableName);
        }

        /// <returns>颜色选择发生变化。</returns>
        private bool DrawColorTagCell(Rect rect, ConfigItem item)
        {
            Color swatch = new(0.22f, 0.22f, 0.22f, 1f);            List<RowColorTag> tags = UniConfigEditorSettings.instance.rowColorTags;
            int index = item.colorTag - 1;
            if (tags != null && index >= 0 && index < tags.Count && tags[index] != null)
                swatch = tags[index].color;

            EditorGUI.DrawRect(Inset(rect, 2f), swatch);
            if (Event.current.type != EventType.MouseDown || !rect.Contains(Event.current.mousePosition))
                return false;

            ShowColorTagMenu(rect, item);
            Event.current.Use();
            return false;
        }

        private void ShowColorTagMenu(Rect rect, ConfigItem item)
        {
            GenericMenu menu = new();
            menu.AddItem(new GUIContent(UniConfigLoc.T("color_tag.none")), item.colorTag <= 0, () =>
            {
                item.colorTag = 0;
                _dirty = true;
                Repaint();
            });

            List<RowColorTag> tags = UniConfigEditorSettings.instance.rowColorTags;
            if (tags != null)
            {
                for (int i = 0; i < tags.Count; i++)
                {
                    int tagValue = i + 1;
                    string label = string.IsNullOrEmpty(tags[i]?.name) ? tagValue.ToString() : tags[i].name;
                    menu.AddItem(new GUIContent(label), item.colorTag == tagValue, () =>
                    {
                        item.colorTag = tagValue;
                        _dirty = true;
                        Repaint();
                    });
                }
            }

            menu.DropDown(rect);
        }

        /// <returns>本帧已移动行，调用方应停止继续绘制。</returns>
        private bool DrawRowMoveButtons(ConfigTable table, int row, Rect rect)
        {
            float btnW = rect.width * 0.5f;
            Rect up = new(rect.x, rect.y + 1f, btnW, rect.height - 2f);
            Rect down = new(rect.x + btnW, rect.y + 1f, btnW, rect.height - 2f);
            using (new EditorGUI.DisabledScope(row <= 0))
            {
                if (GUI.Button(up, new GUIContent("↑", UniConfigLoc.T("row.move_up")), EditorStyles.miniButtonLeft))
                {
                    MoveRow(table, row, row - 1);
                    return true;
                }
            }

            using (new EditorGUI.DisabledScope(table.items == null || row >= table.items.Count - 1))
            {
                if (GUI.Button(down, new GUIContent("↓", UniConfigLoc.T("row.move_down")), EditorStyles.miniButtonRight))
                {
                    MoveRow(table, row, row + 1);
                    return true;
                }
            }

            return false;
        }

        private bool DrawRowDeleteButton(ConfigTable table, int row, Rect rect)
        {
            const float size = 14f;
            Rect button = new(
                rect.x + (rect.width - size) * 0.5f,
                rect.y + (rect.height - size) * 0.5f,
                size,
                size);
            if (!GUI.Button(button, "×", _rowDeleteStyle))
                return false;
            if (!EditorUtility.DisplayDialog(UniConfigLoc.T("delete_row.title"),
                    UniConfigLoc.F("delete_row.confirm", row + 1),
                    UniConfigLoc.T("delete"), UniConfigLoc.T("cancel")))
                return false;

            DeleteRowByIndex(table, row + 1);
            return true;
        }

        private void MoveRow(ConfigTable table, int from, int to)
        {
            if (table?.items == null || from == to)
                return;
            if (from < 0 || to < 0 || from >= table.items.Count || to >= table.items.Count)
                return;

            _history.Break();
            ConfigItem item = table.items[from];
            table.items.RemoveAt(from);
            table.items.Insert(to, item);
            EditorConfigMgr.EnsureAutoRowId(table);
            ConstraintEvaluator.RecalculateRowFormulas(table, from);
            ConstraintEvaluator.RecalculateRowFormulas(table, to);
            table.MarkFkValidationDirty();
            ConstraintEvaluator.EnsureForeignKeyState(table);
            _dirty = true;
            MarkSearchDirty();
        }

        private void DrawSpreadsheetHeaderBlock(
            ConfigTable table,
            List<int> visibleFieldIndices,
            float x0,
            float yStart,
            out float yEnd,
            out bool columnOpsChanged)
        {
            float y = yStart;
            columnOpsChanged = false;
            TrackColumnResize(Event.current);

            float x = x0;
            float fieldsHeaderWidth = (ShowColorTag(table) ? ColorTagColWidth : 0f) + IndexColumnWidth(table);
            DrawCellBackground(new Rect(x, y, fieldsHeaderWidth, HeaderRowHeight), HeaderBg, true);
            GUI.Label(new Rect(x, y, fieldsHeaderWidth, HeaderRowHeight), "fields", _headerStyle);
            x += fieldsHeaderWidth;
            float columnsStartX = x;
            if (Event.current.type == EventType.Repaint)
                _headerDragSlots.Clear();
            foreach (int fi in visibleFieldIndices)
            {
                ConfigField field = table.fields[fi];
                float colWidth = ColumnWidth(table, field);
                Rect nameRect = new(x, y, colWidth, HeaderRowHeight);
                DrawCellBackground(nameRect, HeaderCellColor(table, fi), true);
                bool lockName = UniConfigEditorSettings.instance.IsAutoRowIdField(field.name) || table.misc;
                bool remarkColumn = table.misc && field.name == MiscTableSchema.RemarkField;
                DrawFieldNameHeader(nameRect, table, field, fi, lockName, remarkColumn);
                RememberHeaderDragSlot(fi, nameRect);
                x += colWidth;
            }

            y += HeaderRowHeight;

            x = x0;
            float prefix = (ShowColorTag(table) ? ColorTagColWidth : 0f) + IndexColumnWidth(table);
            DrawCellBackground(new Rect(x, y, prefix, RowHeight), HeaderBg, true);
            GUI.Label(new Rect(x, y, prefix, RowHeight), UniConfigLoc.T("type"), _headerStyle);
            x += prefix;
            foreach (int fi in visibleFieldIndices)
            {
                ConfigField field = table.fields[fi];
                float colWidth = ColumnWidth(table, field);
                Rect typeRect = new(x, y, colWidth, RowHeight);
                DrawCellBackground(typeRect, HeaderBg, true);
                HandleFieldContextClick(table, fi, typeRect);
                Rect typeButtonRect = Inset(typeRect, 1);
                if (table.misc || UniConfigEditorSettings.instance.IsAutoRowIdField(field.name))
                {
                    EditorGUI.BeginDisabledGroup(true);
                    EditorGUI.DropdownButton(typeButtonRect,
                        new GUIContent(FieldUtils.GetTypeButtonLabel(field)), FocusType.Passive);
                    EditorGUI.EndDisabledGroup();
                    x += colWidth;
                    continue;
                }

                if (EditorGUI.DropdownButton(
                        typeButtonRect,
                        new GUIContent(FieldUtils.GetTypeButtonLabel(field)),
                        FocusType.Keyboard))
                {
                    ConfigField capturedField = field;
                    ConfigTable capturedTable = table;
                    SupportableFieldType previousType = field.type;
                    string previousEnum = field.enumTypeFullName ?? string.Empty;
                    FieldUtils.ShowTypeDropdownMenu(typeButtonRect, capturedField, () =>
                    {
                        bool typeChanged = capturedField.type != previousType ||
                                           !string.Equals(capturedField.enumTypeFullName ?? string.Empty, previousEnum,
                                               StringComparison.Ordinal);
                        if (!typeChanged)
                            return;

                        _history.Break();
                        string cellDefault = FieldUtils.GetDefaultCellString(capturedField);
                        if (capturedTable.items != null)
                        {
                            for (int r = 0; r < capturedTable.items.Count; r++)
                                capturedTable.items[r]?.SetValue(capturedField.name, cellDefault);
                        }

                        if (ConstraintEvaluator.FieldHasConstraint(capturedTable, capturedField.name))
                        {
                            bool reconfigure = EditorUtility.DisplayDialog(
                                UniConfigLoc.T("constraint.type_changed.title"),
                                UniConfigLoc.F("constraint.type_changed.msg", capturedField.name),
                                UniConfigLoc.T("constraint.reconfigure"),
                                UniConfigLoc.T("constraint.drop"));
                            if (reconfigure)
                                ConstraintEditorWindow.Open(capturedTable, capturedField.name);
                            else
                                ConstraintEvaluator.RemoveConstraintsOnField(capturedTable, capturedField.name);
                        }

                        capturedTable.MarkFkValidationDirty();
                        ConstraintEvaluator.EnsureForeignKeyState(capturedTable);
                        _dirty = true;
                        Repaint();
                    });
                }

                x += colWidth;
            }

            y += RowHeight;

            x = x0;
            float opsPrefix = (ShowColorTag(table) ? ColorTagColWidth : 0f) + IndexColumnWidth(table);
            DrawCellBackground(new Rect(x, y, opsPrefix, OpsRowHeight), HeaderBg, true);
            GUI.Label(new Rect(x, y, opsPrefix, OpsRowHeight), ShowColorTag(table) ? "tag / row" : "row", _headerStyle);
            x += opsPrefix;
            foreach (int fi in visibleFieldIndices)
            {
                float colWidth = ColumnWidth(table, table.fields[fi]);
                Rect op = new(x, y, colWidth, OpsRowHeight);
                DrawCellBackground(op, HeaderBg, true);
                HandleFieldContextClick(table, fi, op);
                if (DrawColumnOps(op, table, fi))
                {
                    columnOpsChanged = true;
                    break;
                }

                x += colWidth;
            }

            y += OpsRowHeight;
            yEnd = y;
            DrawHeaderDropLine(table, visibleFieldIndices, columnsStartX, yStart, yEnd);
        }

        /// <summary>
        /// 在类型行下方绘制列顺序按钮：移到最前、左移、右移、移到最后。
        /// 返回 true 表示结构已变化，应中断本帧后续绘制。
        /// </summary>
        private bool DrawColumnOps(Rect cell, ConfigTable table, int fieldIndex)
        {
            const float btnW = 24f;
            const float btnH = 20f;
            int count = table.fields == null ? 0 : table.fields.Count;
            int front = FrontIndexAfterMove(table, fieldIndex);
            bool atFront = fieldIndex == front;
            bool atEnd = count <= 0 || fieldIndex >= count - 1;
            float totalW = btnW * 4f;
            float startX = cell.width >= totalW
                ? cell.x + (cell.width - totalW) * 0.5f
                : cell.x;
            float startY = cell.y + (cell.height - btnH) * 0.5f;

            using (new EditorGUI.DisabledScope(table.misc || atFront))
            {
                if (GUI.Button(new Rect(startX, startY, btnW, btnH),
                        new GUIContent("<<", UniConfigLoc.T("move_front")), _colMoveLeft))
                {
                    MoveField(table, fieldIndex, front);
                    _history.Break();
                    _dirty = true;
                    return true;
                }
            }

            using (new EditorGUI.DisabledScope(table.misc || fieldIndex <= 0))
            {
                if (GUI.Button(new Rect(startX + btnW, startY, btnW, btnH),
                        new GUIContent("<", UniConfigLoc.T("move_left")), _colMoveMid))
                {
                    SwapFields(table, fieldIndex, fieldIndex - 1);
                    _history.Break();
                    _dirty = true;
                    return true;
                }
            }

            using (new EditorGUI.DisabledScope(table.misc || atEnd))
            {
                if (GUI.Button(new Rect(startX + btnW * 2f, startY, btnW, btnH),
                        new GUIContent(">", UniConfigLoc.T("move_right")), _colMoveMid))
                {
                    SwapFields(table, fieldIndex, fieldIndex + 1);
                    _history.Break();
                    _dirty = true;
                    return true;
                }
            }

            using (new EditorGUI.DisabledScope(table.misc || atEnd))
            {
                if (GUI.Button(new Rect(startX + btnW * 3f, startY, btnW, btnH),
                        new GUIContent(">>", UniConfigLoc.T("move_back")), _colMoveRight))
                {
                    MoveField(table, fieldIndex, count - 1);
                    _history.Break();
                    _dirty = true;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 移到最前之后的下标。有 id 列时排在 id 后面；移动的就是 id 列时放到 0。
        /// </summary>
        private static int FrontIndexAfterMove(ConfigTable table, int from)
        {
            int idIndex = FindIdColumn(table);
            if (idIndex < 0 || from == idIndex)
                return 0;
            // 先删掉再插入：from 在 id 前面时，id 会左移一格，插在旧的 id 下标才是 id 后面。
            return from < idIndex ? idIndex : idIndex + 1;
        }

        private static int FindIdColumn(ConfigTable table)
        {
            if (table?.fields == null)
                return -1;
            for (int i = 0; i < table.fields.Count; i++)
            {
                if (string.Equals(table.fields[i].name, UniConfigEditorSettings.AutoRowIdFieldName,
                        StringComparison.Ordinal))
                    return i;
            }

            return -1;
        }

        #endregion

        #region Column mask (Unity MaskField)

        private void HandleRenameClickOutside()
        {
            if (_renameTarget != RenameTarget.None &&
                Event.current.type == EventType.MouseDown &&
                GUI.GetNameOfFocusedControl() != RenameControlName)
                CommitRename();
        }

        private static int BuildColumnMask(ConfigTable table, HashSet<string> selected,
            bool mapFullSelectionToEverything)
        {
            int mask = 0;
            int count = Mathf.Min(table.fields.Count, 32);
            for (int i = 0; i < count; i++)
                if (selected.Contains(table.fields[i].name))
                    mask |= 1 << i;

            // 全选时与 MaskField 的 Everything(-1) 对齐，避免来回跳动
            // 删列下拉默认空选，不做 Everything 映射
            if (mapFullSelectionToEverything)
            {
                int allBits = count >= 32 ? -1 : (1 << count) - 1;
                if (count > 0 && mask == allBits)
                    return -1;
            }

            return mask;
        }

        private static void ApplyColumnMask(ConfigTable table, HashSet<string> selected, int mask)
        {
            selected.Clear();
            int count = Mathf.Min(table.fields.Count, 32);

            // MaskField: -1 = Everything, 0 = Nothing
            if (mask == -1)
            {
                for (int i = 0; i < count; i++)
                    selected.Add(table.fields[i].name);
                return;
            }

            for (int i = 0; i < count; i++)
                if ((mask & (1 << i)) != 0)
                    selected.Add(table.fields[i].name);
        }

        #endregion

        #region Search helpers

        private static bool MatchRegex(string text, string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return true;
            if (string.IsNullOrEmpty(text)) return false;
            try
            {
                return Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private void MarkSearchDirty()
        {
            _searchDirty = true;
            _searchDirtyAt = EditorApplication.timeSinceStartup;
            if (!string.IsNullOrEmpty(_dataSearch))
            {
                _searchJobId++;
                _isSearching = true;
                _displayRowIndices = new List<int>();
            }
        }

        private void ResetAsyncSearchState()
        {
            _searchJobId++;
            _searchDirty = true;
            _searchDirtyAt = 0;
            _isSearching = false;
            _readySearchPattern = string.Empty;
            _readyItemCount = -1;
            _displayRowIndices = new List<int>();
            _dataSearch = string.Empty;
        }

        private void TickAsyncSearch(ConfigTable table)
        {
            if (table?.items == null)
                return;

            if (_readyItemCount >= 0 && _readyItemCount != table.items.Count && !_searchDirty && !_isSearching)
                MarkSearchDirty();

            string pattern = _dataSearch ?? string.Empty;

            // 清空搜索：主线程快速恢复全量索引
            if (string.IsNullOrEmpty(pattern))
            {
                if (_searchDirty || _isSearching || _readyItemCount != table.items.Count ||
                    !string.IsNullOrEmpty(_readySearchPattern))
                {
                    _searchJobId++;
                    _isSearching = false;
                    _searchDirty = false;
                    FillAllRowIndices(table);
                    _readySearchPattern = string.Empty;
                    _readyItemCount = table.items.Count;
                }

                return;
            }

            if (_searchDirty)
            {
                if (EditorApplication.timeSinceStartup - _searchDirtyAt < SearchDebounceSeconds)
                {
                    Repaint();
                    return;
                }

                _searchDirty = false;
                StartAsyncSearchJob(table, pattern);
            }
        }

        private void FillAllRowIndices(ConfigTable table)
        {
            int n = table.items?.Count ?? 0;
            List<int> list = new(n);
            for (int i = 0; i < n; i++)
                list.Add(i);
            _displayRowIndices = list;
        }

        private void StartAsyncSearchJob(ConfigTable table, string pattern)
        {
            int jobId = ++_searchJobId;
            _isSearching = true;
            if (_dataPageIndex != 0)
            {
                _dataPageIndex = 0;
                ClearGridFocus();
            }

            string[] columns = _searchColumns.ToArray();
            int rowCount = table.items.Count;
            string[][] snapshot = new string[rowCount][];
            for (int i = 0; i < rowCount; i++)
            {
                ConfigItem item = table.items[i];
                string[] values = new string[columns.Length];
                for (int c = 0; c < columns.Length; c++)
                    values[c] = item.GetValue(columns[c]) ?? string.Empty;
                snapshot[i] = values;
            }

            _status = UniConfigLoc.F("status.searching", table.moduleName, table.tableName);

            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<int> result = new();
                Regex regex = null;
                bool useRegex = true;
                try
                {
                    regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                }
                catch (ArgumentException)
                {
                    useRegex = false;
                }

                for (int i = 0; i < snapshot.Length; i++)
                {
                    string[] values = snapshot[i];
                    bool match = false;
                    if (columns.Length == 0)
                    {
                        match = false;
                    }
                    else if (useRegex)
                    {
                        for (int c = 0; c < values.Length; c++)
                            if (regex.IsMatch(values[c]))
                            {
                                match = true;
                                break;
                            }
                    }
                    else
                    {
                        for (int c = 0; c < values.Length; c++)
                            if (values[c].IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                match = true;
                                break;
                            }
                    }

                    if (match)
                        result.Add(i);
                }

                EditorApplication.delayCall += () =>
                {
                    if (jobId != _searchJobId)
                        return;

                    _displayRowIndices = result;
                    _readySearchPattern = pattern;
                    _readyItemCount = rowCount;
                    _isSearching = false;
                    _status = UniConfigLoc.F("status.search_done", result.Count, rowCount);
                    Repaint();
                };
            });
        }

        private List<int> GetVisibleFieldIndices(ConfigTable table)
        {
            List<int> list = new();
            int remark = -1;
            for (int i = 0; i < table.fields.Count; i++)
            {
                if (table.misc && table.fields[i].name == MiscTableSchema.RemarkField)
                {
                    remark = i;
                    continue;
                }

                if (_visibleColumns.Contains(table.fields[i].name))
                    list.Add(i);
            }

            if (remark >= 0)
                list.Add(remark);
            return list;
        }

        private static string FieldNameControl(int fieldIndex)
        {
            return "UniConfigFieldName_" + fieldIndex;
        }

        /// <summary>有备注时，鼠标停在字段名上会显示备注。</summary>
        private static GUIContent FieldTitleContent(string title, ConfigField field)
        {
            string remark = field?.remark?.Trim();
            return string.IsNullOrEmpty(remark)
                ? new GUIContent(title ?? string.Empty)
                : new GUIContent(title ?? string.Empty, remark);
        }

        private void DrawFieldNameHeader(Rect nameRect, ConfigTable table, ConfigField field, int fieldIndex,
            bool lockName, bool remarkColumn)
        {
            DrawColumnResizeHandle(nameRect, table, field);
            Rect labelRect = nameRect;
            labelRect.xMax -= ColumnResizeHandle * 0.5f;
            if (remarkColumn)
            {
                GUI.Label(labelRect, FieldTitleContent(UniConfigLoc.T("remark"), field), _columnTitleStyle);
                return;
            }

            Event e = Event.current;
            bool canDrag = !table.misc && !remarkColumn;
            Rect dragRect = labelRect;
            dragRect.xMax = Mathf.Max(dragRect.xMin, dragRect.xMax - ColumnResizeHandle);
            if (canDrag && _headerEditField < 0)
                EditorGUIUtility.AddCursorRect(dragRect, MouseCursor.MoveArrow);
            HandleFieldContextClick(table, fieldIndex, labelRect);
            if (canDrag && _headerEditField < 0 && e.type == EventType.MouseDown && e.button == 0 &&
                e.clickCount < 2 && dragRect.Contains(e.mousePosition))
            {
                _headerRemarkField = fieldIndex;
                _remarkFieldIndex = fieldIndex;
                BeginHeaderDrag(table, fieldIndex);
                e.Use();
            }

            if (lockName)
            {
                GUI.Label(labelRect, FieldTitleContent(field.name, field), _columnTitleStyle);
                return;
            }

            string control = FieldNameControl(fieldIndex);
            bool editing = _headerEditField == fieldIndex;
            if (!editing && e.type == EventType.MouseDown && e.button == 0 && labelRect.Contains(e.mousePosition))
            {
                _headerRemarkField = fieldIndex;
                if (e.clickCount >= 2)
                {
                    CancelHeaderDrag();
                    BeginHeaderRename(table, fieldIndex, false);
                    editing = true;
                    e.Use();
                }
            }

            if (!editing)
            {
                GUI.Label(labelRect, FieldTitleContent(field.name, field), _columnTitleStyle);
                return;
            }

            GUI.SetNextControlName(control);
            if (!_headerEditSawFocus)
                EditorGUI.FocusTextInControl(control);
            _headerEditBuffer = EditorGUI.TextField(Inset(labelRect, 1), _headerEditBuffer ?? field.name, _columnTitleStyle);
            if (GUI.GetNameOfFocusedControl() == control)
            {
                if (_headerEditSelectAll && TrySelectAllFocusedText())
                    _headerEditSelectAll = false;
                _headerEditSawFocus = true;
            }
            else if (_headerEditSawFocus && e.type == EventType.Repaint)
                CommitHeaderEdit(table);
        }

        /// <summary>
        /// 把表头切到内联重命名。新字段会顺带全选默认名，方便直接覆盖。
        /// </summary>
        private void BeginHeaderRename(ConfigTable table, int fieldIndex, bool selectAll)
        {
            if (table?.fields == null || fieldIndex < 0 || fieldIndex >= table.fields.Count)
                return;

            ConfigField field = table.fields[fieldIndex];
            _headerEditField = fieldIndex;
            _headerRemarkField = fieldIndex;
            _remarkFieldIndex = fieldIndex;
            _headerEditBuffer = field.name;
            _headerEditOriginal = field.name;
            _headerEditSawFocus = false;
            _headerEditSelectAll = selectAll;
        }

        private static FieldInfo _recycledEditorField;
        private static bool _recycledEditorResolved;

        private static bool TrySelectAllFocusedText()
        {
            TextEditor editor = RecycledTextEditor();
            if (editor == null || string.IsNullOrEmpty(editor.text))
            {
                int id = GUIUtility.keyboardControl;
                if (id == 0)
                    return false;
                editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), id);
            }

            if (editor == null || string.IsNullOrEmpty(editor.text))
                return false;

            editor.SelectAll();
            return editor.cursorIndex != editor.selectIndex;
        }

        /// <summary>EditorGUI.TextField 用的是内部回收编辑器，全选要作用在它上面。</summary>
        private static TextEditor RecycledTextEditor()
        {
            if (!_recycledEditorResolved)
            {
                _recycledEditorResolved = true;
                _recycledEditorField = typeof(EditorGUI).GetField(
                    "s_RecycledEditor",
                    BindingFlags.Static | BindingFlags.NonPublic);
            }

            return _recycledEditorField?.GetValue(null) as TextEditor;
        }

        /// <summary>把指定列滚进表格视口，新列在最右侧时也能直接改名。</summary>
        private void ScrollFieldIntoView(ConfigTable table, int fieldIndex)
        {
            if (table?.fields == null)
                return;

            List<int> visible = GetVisibleFieldIndices(table);
            float x = (ShowColorTag(table) ? ColorTagColWidth : 0f) + IndexColumnWidth(table);
            float width = 0f;
            bool found = false;
            for (int i = 0; i < visible.Count; i++)
            {
                int fi = visible[i];
                if (fi < 0 || fi >= table.fields.Count)
                    continue;

                float col = ColumnWidth(table, table.fields[fi]);
                if (fi == fieldIndex)
                {
                    width = col;
                    found = true;
                    break;
                }

                x += col;
            }

            if (!found)
                return;

            float viewWidth = _gridViewWidth > 1f
                ? _gridViewWidth
                : Mathf.Max(ColWidth, position.width - TreePaneWidth);
            viewWidth = Mathf.Max(ColWidth, viewWidth - VerticalBarThickness());
            float right = x + width + GridScrollPadX;
            if (right > _gridScroll.x + viewWidth)
                _gridScroll.x = right - viewWidth;
            if (_gridScroll.x > x)
                _gridScroll.x = Mathf.Max(0f, x);
        }

        private struct HeaderDragSlot
        {
            public int FieldIndex;
            public Rect ScreenRect;
        }

        private void UpdateHeaderDrag(Event e)
        {
            _headerDragControlId = GUIUtility.GetControlID("UniConfigHeaderDrag".GetHashCode(), FocusType.Passive);
            if (_headerDragField < 0 || e == null)
                return;

            EditorGUIUtility.AddCursorRect(new Rect(0f, 0f, position.width, position.height), MouseCursor.MoveArrow);
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                CancelHeaderDrag();
                e.Use();
                Repaint();
                return;
            }

            Vector2 screen = GUIUtility.GUIToScreenPoint(e.mousePosition);
            if (e.type == EventType.MouseDrag && e.button == 0 &&
                (GUIUtility.hotControl == _headerDragControlId || GUIUtility.hotControl == 0))
            {
                if (!_headerDragActive && (screen - _headerDragPressScreen).sqrMagnitude >= 16f)
                    _headerDragActive = true;
                if (_headerDragActive)
                    UpdateHeaderDropIndex(screen);
                e.Use();
                Repaint();
                return;
            }

            if (_headerDragActive && e.type == EventType.Repaint)
            {
                UpdateHeaderDropIndex(screen);
                AutoScrollHeaderDrag(screen);
            }

            if (e.type != EventType.MouseUp || e.button != 0)
                return;
            if (GUIUtility.hotControl != _headerDragControlId && GUIUtility.hotControl != 0)
            {
                CancelHeaderDrag();
                return;
            }

            if (_headerDragActive)
                FinishHeaderDrag();
            CancelHeaderDrag();
            e.Use();
            Repaint();
        }

        private void BeginHeaderDrag(ConfigTable table, int fieldIndex)
        {
            if (table == null)
                return;
            _headerDragField = fieldIndex;
            _headerDragDropIndex = fieldIndex;
            _headerDragActive = false;
            _headerDragPressScreen = GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
            _headerDragModule = table.moduleName;
            _headerDragTable = table.tableName;
            GUIUtility.hotControl = _headerDragControlId;
            Repaint();
        }

        private void CancelHeaderDrag()
        {
            if (GUIUtility.hotControl == _headerDragControlId)
                GUIUtility.hotControl = 0;
            _headerDragField = -1;
            _headerDragDropIndex = -1;
            _headerDragActive = false;
            _headerDragModule = null;
            _headerDragTable = null;
        }

        private struct RowDragSlot
        {
            public int RowIndex;
            public Rect ScreenRect;
        }

        private void UpdateRowDrag(Event e)
        {
            _rowDragControlId = GUIUtility.GetControlID("UniConfigRowDrag".GetHashCode(), FocusType.Passive);
            if (_rowDragIndex < 0 || e == null)
                return;

            EditorGUIUtility.AddCursorRect(new Rect(0f, 0f, position.width, position.height), MouseCursor.MoveArrow);
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                CancelRowDrag();
                e.Use();
                Repaint();
                return;
            }

            Vector2 screen = GUIUtility.GUIToScreenPoint(e.mousePosition);
            if (e.type == EventType.MouseDrag && e.button == 0 &&
                (GUIUtility.hotControl == _rowDragControlId || GUIUtility.hotControl == 0))
            {
                if (!_rowDragActive && (screen - _rowDragPressScreen).sqrMagnitude >= 16f)
                    _rowDragActive = true;
                if (_rowDragActive)
                    UpdateRowDropIndex(screen);
                e.Use();
                Repaint();
                return;
            }

            if (_rowDragActive && e.type == EventType.Repaint)
            {
                UpdateRowDropIndex(screen);
                AutoScrollRowDrag(screen);
            }

            if (e.type != EventType.MouseUp || e.button != 0)
                return;
            if (GUIUtility.hotControl != _rowDragControlId && GUIUtility.hotControl != 0)
            {
                CancelRowDrag();
                return;
            }

            if (_rowDragActive)
                FinishRowDrag();
            CancelRowDrag();
            e.Use();
            Repaint();
        }

        private void HandleRowDragPress(ConfigTable table, int row, Rect numberRect)
        {
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !numberRect.Contains(e.mousePosition))
                return;
            if (_headerDragField >= 0)
                return;
            if (GUIUtility.hotControl != 0 && GUIUtility.hotControl != _rowDragControlId)
                return;

            BeginRowDrag(table, row);
            e.Use();
        }

        private void BeginRowDrag(ConfigTable table, int row)
        {
            if (table == null)
                return;
            _rowDragIndex = row;
            _rowDragDropIndex = row;
            _rowDragActive = false;
            _rowDragPressScreen = GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
            _rowDragModule = table.moduleName;
            _rowDragTable = table.tableName;
            GUIUtility.hotControl = _rowDragControlId;
            Repaint();
        }

        private void CancelRowDrag()
        {
            if (GUIUtility.hotControl == _rowDragControlId)
                GUIUtility.hotControl = 0;
            _rowDragIndex = -1;
            _rowDragDropIndex = -1;
            _rowDragActive = false;
            _rowDragModule = null;
            _rowDragTable = null;
        }

        private void FinishRowDrag()
        {
            ConfigTable table = CurrentTable();
            if (!IsRowDragTable(table) || table.items == null)
                return;
            int from = _rowDragIndex;
            int count = table.items.Count;
            if (from < 0 || from >= count)
                return;

            int dest = Mathf.Clamp(_rowDragDropIndex, 0, count);
            int insert = from < dest ? dest - 1 : dest;
            if (insert == from)
                return;

            MoveRow(table, from, insert);
        }

        private void UpdateRowDropIndex(Vector2 screen)
        {
            if (_rowDragSlots.Count == 0)
                return;

            RowDragSlot first = _rowDragSlots[0];
            if (screen.y < first.ScreenRect.yMin)
            {
                _rowDragDropIndex = first.RowIndex;
                return;
            }

            for (int i = 0; i < _rowDragSlots.Count; i++)
            {
                Rect rect = _rowDragSlots[i].ScreenRect;
                if (screen.y > rect.yMax)
                    continue;

                if (screen.y <= rect.center.y)
                    _rowDragDropIndex = _rowDragSlots[i].RowIndex;
                else if (i + 1 < _rowDragSlots.Count)
                    _rowDragDropIndex = _rowDragSlots[i + 1].RowIndex;
                else
                    _rowDragDropIndex = _rowDragSlots[i].RowIndex + 1;
                return;
            }

            RowDragSlot last = _rowDragSlots[_rowDragSlots.Count - 1];
            _rowDragDropIndex = last.RowIndex + 1;
        }

        private void AutoScrollRowDrag(Vector2 screen)
        {
            Rect view = _rowDragViewportScreen;
            if (view.height <= 1f)
                return;

            const float edge = 24f;
            const float speed = 14f;
            float delta = 0f;
            if (screen.y < view.yMin + edge)
                delta = -speed;
            else if (screen.y > view.yMax - edge)
                delta = speed;
            if (Mathf.Abs(delta) < 0.01f)
                return;

            float next = Mathf.Max(0f, _gridScroll.y + delta);
            if (Mathf.Abs(next - _gridScroll.y) < 0.01f)
                return;
            _gridScroll.y = next;
            Repaint();
        }

        private void RememberRowDragViewport(Rect view)
        {
            if (Event.current.type != EventType.Repaint || view.height <= 1f)
                return;
            Vector2 min = GUIUtility.GUIToScreenPoint(view.min);
            Vector2 max = GUIUtility.GUIToScreenPoint(view.max);
            _rowDragViewportScreen = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void RememberRowDragSlot(int rowIndex, Rect rect)
        {
            if (Event.current.type != EventType.Repaint || rect.height <= 0f)
                return;
            Vector2 min = GUIUtility.GUIToScreenPoint(rect.min);
            Vector2 max = GUIUtility.GUIToScreenPoint(rect.max);
            _rowDragSlots.Add(new RowDragSlot
            {
                RowIndex = rowIndex,
                ScreenRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y)
            });
        }

        private bool IsRowDragTable(ConfigTable table)
        {
            return table != null &&
                   string.Equals(_rowDragModule, table.moduleName, StringComparison.Ordinal) &&
                   string.Equals(_rowDragTable, table.tableName, StringComparison.Ordinal);
        }

        private bool IsRowDragSource(ConfigTable table, int row)
        {
            return _rowDragIndex == row && IsRowDragTable(table);
        }

        private void DrawRowDropLine(float x, float y, float width, int row, int rowCount)
        {
            if (Event.current.type != EventType.Repaint || !_rowDragActive)
                return;
            ConfigTable table = CurrentTable();
            if (!IsRowDragTable(table) || rowCount <= 0)
                return;

            int from = _rowDragIndex;
            if (from < 0 || from >= rowCount)
                return;
            int dest = Mathf.Clamp(_rowDragDropIndex, 0, rowCount);
            int insert = from < dest ? dest - 1 : dest;
            if (insert == from)
                return;

            if (row == dest)
                EditorGUI.DrawRect(new Rect(x, y - 1f, width, 2f), HeaderDropLine);
            else if (dest >= rowCount && row == rowCount - 1)
                EditorGUI.DrawRect(new Rect(x, y + RowHeight - 1f, width, 2f), HeaderDropLine);
        }

        private void FinishHeaderDrag()
        {
            ConfigTable table = CurrentTable();
            if (!IsHeaderDragTable(table) || table.fields == null)
                return;
            int from = _headerDragField;
            int count = table.fields.Count;
            if (from < 0 || from >= count)
                return;

            int dest = Mathf.Clamp(_headerDragDropIndex, 0, count);
            int insert = from < dest ? dest - 1 : dest;
            if (insert == from)
                return;

            _history.Break();
            MoveField(table, from, insert);
            _remarkFieldIndex = RemapMovedIndex(_remarkFieldIndex, from, insert);
            _headerRemarkField = RemapMovedIndex(_headerRemarkField, from, insert);
            if (_headerEditField >= 0)
                _headerEditField = RemapMovedIndex(_headerEditField, from, insert);
            _dirty = true;
        }

        private static int RemapMovedIndex(int index, int from, int insert)
        {
            if (index < 0)
                return index;
            if (index == from)
                return insert;
            if (from < insert)
            {
                if (index > from && index <= insert)
                    return index - 1;
            }
            else if (index >= insert && index < from)
            {
                return index + 1;
            }

            return index;
        }

        private void UpdateHeaderDropIndex(Vector2 screen)
        {
            if (_headerDragSlots.Count == 0)
                return;

            HeaderDragSlot first = _headerDragSlots[0];
            if (screen.x < first.ScreenRect.xMin)
            {
                _headerDragDropIndex = first.FieldIndex;
                return;
            }

            for (int i = 0; i < _headerDragSlots.Count; i++)
            {
                Rect rect = _headerDragSlots[i].ScreenRect;
                if (screen.x > rect.xMax)
                    continue;

                if (screen.x <= rect.center.x)
                    _headerDragDropIndex = _headerDragSlots[i].FieldIndex;
                else if (i + 1 < _headerDragSlots.Count)
                    _headerDragDropIndex = _headerDragSlots[i + 1].FieldIndex;
                else
                    _headerDragDropIndex = CurrentTable()?.fields?.Count ?? _headerDragSlots[i].FieldIndex + 1;
                return;
            }

            _headerDragDropIndex = CurrentTable()?.fields?.Count ?? 0;
        }

        private void AutoScrollHeaderDrag(Vector2 screen)
        {
            Rect view = _headerDragViewportScreen;
            if (view.width <= 1f)
                return;

            const float edge = 28f;
            const float speed = 18f;
            float delta = 0f;
            if (screen.x < view.xMin + edge)
                delta = -speed;
            else if (screen.x > view.xMax - edge)
                delta = speed;
            if (Mathf.Abs(delta) < 0.01f)
                return;

            float next = Mathf.Max(0f, _gridScroll.x + delta);
            if (Mathf.Abs(next - _gridScroll.x) < 0.01f)
                return;
            _gridScroll.x = next;
            Repaint();
        }

        private void RememberHeaderDragViewport(Rect view)
        {
            if (Event.current.type != EventType.Repaint || view.width <= 1f)
                return;
            Vector2 min = GUIUtility.GUIToScreenPoint(view.min);
            Vector2 max = GUIUtility.GUIToScreenPoint(view.max);
            _headerDragViewportScreen = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void RememberHeaderDragSlot(int fieldIndex, Rect rect)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0f)
                return;
            Vector2 min = GUIUtility.GUIToScreenPoint(rect.min);
            Vector2 max = GUIUtility.GUIToScreenPoint(rect.max);
            _headerDragSlots.Add(new HeaderDragSlot
            {
                FieldIndex = fieldIndex,
                ScreenRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y)
            });
        }

        private bool IsHeaderDragTable(ConfigTable table)
        {
            return table != null &&
                   string.Equals(_headerDragModule, table.moduleName, StringComparison.Ordinal) &&
                   string.Equals(_headerDragTable, table.tableName, StringComparison.Ordinal);
        }

        private Color HeaderCellColor(ConfigTable table, int fieldIndex)
        {
            if (!IsHeaderDragTable(table) || _headerDragField != fieldIndex)
                return HeaderBg;
            return _headerDragActive ? HeaderDragBg : HeaderPressBg;
        }

        private void DrawHeaderDropLine(ConfigTable table, List<int> visible, float columnsStartX, float yStart,
            float yEnd)
        {
            if (Event.current.type != EventType.Repaint || !_headerDragActive || !IsHeaderDragTable(table))
                return;
            if (visible == null || table.fields == null)
                return;

            int from = _headerDragField;
            int count = table.fields.Count;
            if (from < 0 || from >= count)
                return;
            int dest = Mathf.Clamp(_headerDragDropIndex, 0, count);
            int insert = from < dest ? dest - 1 : dest;
            if (insert == from)
                return;

            float x = columnsStartX;
            for (int i = 0; i < visible.Count; i++)
            {
                int fi = visible[i];
                if (fi >= dest)
                {
                    EditorGUI.DrawRect(new Rect(x - 1f, yStart, 2f, Mathf.Max(2f, yEnd - yStart)), HeaderDropLine);
                    return;
                }

                if (fi >= 0 && fi < count)
                    x += ColumnWidth(table, table.fields[fi]);
            }

            EditorGUI.DrawRect(new Rect(x - 1f, yStart, 2f, Mathf.Max(2f, yEnd - yStart)), HeaderDropLine);
        }

        private void HandleFieldContextClick(ConfigTable table, int fieldIndex, Rect rect)
        {
            Event e = Event.current;
            if (table == null || table.misc || e.type != EventType.ContextClick || !rect.Contains(e.mousePosition))
                return;
            if (table.fields == null || fieldIndex < 0 || fieldIndex >= table.fields.Count)
                return;
            if (_headerEditField == fieldIndex)
                return;

            ShowFieldHeaderMenu(table, fieldIndex);
            e.Use();
        }

        private void ShowFieldHeaderMenu(ConfigTable table, int fieldIndex)
        {
            string fieldName = table.fields[fieldIndex].name;
            bool locked = UniConfigEditorSettings.instance.IsAutoRowIdField(fieldName);
            GenericMenu menu = new();
            menu.AddItem(new GUIContent(UniConfigLoc.T("field.add")), false, () => InsertFieldAfter(table, fieldName));
            if (locked)
                menu.AddDisabledItem(new GUIContent(UniConfigLoc.T("field.delete")));
            else
                menu.AddItem(new GUIContent(UniConfigLoc.T("field.delete")), false,
                    () => DeleteSingleField(table, fieldName));
            menu.ShowAsContext();
        }

        private void InsertFieldAfter(ConfigTable table, string fieldName)
        {
            if (table == null)
                return;
            int index = table.GetFieldIndex(fieldName);
            AddField(table, index < 0 ? -1 : index + 1);
        }

        private bool TryHandleHeaderEditHotkeys()
        {
            if (_headerEditField < 0)
                return false;

            Event e = Event.current;
            if (e.type != EventType.KeyDown)
                return false;

            bool isEnter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter ||
                           e.character == '\n' || e.character == '\r';
            bool isEscape = e.keyCode == KeyCode.Escape;
            if (!isEnter && !isEscape)
                return false;

            e.Use();
            if (isEscape)
                CancelHeaderEdit();
            else
                CommitHeaderEdit(CurrentTable());
            Repaint();
            return true;
        }

        private void CommitHeaderEdit(ConfigTable table)
        {
            int index = _headerEditField;
            string newName = (_headerEditBuffer ?? string.Empty).Trim();
            string oldName = _headerEditOriginal;
            CancelHeaderEdit();
            if (table?.fields == null || index < 0 || index >= table.fields.Count)
                return;

            ConfigField field = table.fields[index];
            oldName ??= field.name;
            if (newName == oldName || !FieldUtils.IsValidIdentifier(newName) || table.GetFieldIndex(newName) >= 0)
                return;

            RenameField(table, oldName, newName);
            field.name = newName;
            RemapColumnName(table, oldName, newName);
            _history.RecordFieldRenamed(table, oldName, newName, UniConfigLoc.T("edit.rename"));
            table.MarkFkValidationDirty();
            ConstraintEvaluator.EnsureForeignKeyState(table);
            _dirty = true;
            MarkSearchDirty();
        }

        private void CancelHeaderEdit()
        {
            _headerEditField = -1;
            _headerEditBuffer = null;
            _headerEditOriginal = null;
            _headerEditSawFocus = false;
            _headerEditSelectAll = false;
            GUIUtility.keyboardControl = 0;
            EditorGUIUtility.editingTextField = false;
        }

        private string FocusedFieldRemark(ConfigTable table)
        {
            if (table == null || table.misc || table.fields == null)
                return null;

            if (_headerEditField >= 0 && table.fields != null &&
                _headerEditField < table.fields.Count)
                return table.fields[_headerEditField].remark ?? string.Empty;
            if (_headerRemarkField >= 0 && table.fields != null &&
                _headerRemarkField < table.fields.Count)
                return table.fields[_headerRemarkField].remark ?? string.Empty;

            string focused = GUI.GetNameOfFocusedControl();
            const string prefix = "UniConfigFieldName_";
            if (string.IsNullOrEmpty(focused) || !focused.StartsWith(prefix, StringComparison.Ordinal))
                return null;
            if (!int.TryParse(focused.Substring(prefix.Length), out int index))
                return null;
            if (index < 0 || index >= table.fields.Count)
                return null;
            return table.fields[index].remark ?? string.Empty;
        }

        private void ResetColumnSelections(ConfigTable table)
        {
            _searchColumns.Clear();
            _visibleColumns.Clear();
            _columnsToDelete.Clear();
            foreach (ConfigField field in table.fields)
                _searchColumns.Add(field.name);

            UniConfigEditorSettings settings = UniConfigEditorSettings.instance;
            if (settings.TryGetVisibleColumns(table.moduleName, table.tableName, out List<string> saved))
            {
                foreach (string name in saved)
                    if (table.GetFieldIndex(name) >= 0)
                        _visibleColumns.Add(name);
            }
            else
            {
                foreach (ConfigField field in table.fields)
                    if (!settings.IsAutoRowIdField(field.name))
                        _visibleColumns.Add(field.name);
                if (table.fields != null && table.fields.Count > 0)
                    SaveVisibleColumns(table);
            }

            _searchColumnsInitialized = true;
            _visibleColumnsInitialized = true;
        }

        private void SaveVisibleColumns(ConfigTable table)
        {
            if (table == null)
                return;
            UniConfigEditorSettings.instance.SetVisibleColumns(table.moduleName, table.tableName, _visibleColumns);
        }

        private void SyncColumnSelections(ConfigTable table)
        {
            if (!_searchColumnsInitialized || !_visibleColumnsInitialized)
            {
                ResetColumnSelections(table);
                return;
            }

            _searchColumns.RemoveWhere(name => table.GetFieldIndex(name) < 0);
            _visibleColumns.RemoveWhere(name => table.GetFieldIndex(name) < 0);
            _columnsToDelete.RemoveWhere(name => table.GetFieldIndex(name) < 0);
            if (table.misc && table.GetFieldIndex(MiscTableSchema.RemarkField) >= 0)
            {
                _searchColumns.Add(MiscTableSchema.RemarkField);
                _visibleColumns.Add(MiscTableSchema.RemarkField);
            }
        }

        private void RemapColumnName(ConfigTable table, string oldName, string newName)
        {
            if (table == null || string.IsNullOrEmpty(oldName) || string.IsNullOrEmpty(newName) ||
                string.Equals(oldName, newName, StringComparison.Ordinal))
                return;

            if (CurrentTable() == table)
            {
                if (_searchColumns.Remove(oldName))
                    _searchColumns.Add(newName);
                if (_visibleColumns.Remove(oldName))
                    _visibleColumns.Add(newName);
                if (_columnsToDelete.Remove(oldName))
                    _columnsToDelete.Add(newName);
                SaveVisibleColumns(table);
            }
            else if (UniConfigEditorSettings.instance.TryGetVisibleColumns(
                         table.moduleName, table.tableName, out List<string> columns))
            {
                bool changed = false;
                for (int i = 0; i < columns.Count; i++)
                {
                    if (!string.Equals(columns[i], oldName, StringComparison.Ordinal))
                        continue;
                    columns[i] = newName;
                    changed = true;
                }

                if (changed)
                    UniConfigEditorSettings.instance.SetVisibleColumns(table.moduleName, table.tableName, columns);
            }

            UniConfigEditorSettings.instance.RenameColumnWidthField(
                table.moduleName, table.tableName, oldName, newName);
        }

        #endregion

        #region Shared UI

        private void DrawStatusBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            ConfigTable table = CurrentTable();
            string focusedRemark = FocusedFieldRemark(table);
            bool fkBad = focusedRemark == null && table != null && table.dataLoaded && table.HasFkViolations;
            bool rangeBad = focusedRemark == null && table != null && table.dataLoaded && table.HasRangeViolations;
            string statusText;
            if (focusedRemark != null)
            {
                statusText = string.IsNullOrWhiteSpace(focusedRemark)
                    ? UniConfigLoc.T("remark.none")
                    : focusedRemark.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
            }
            else if (fkBad)
            {
                statusText = string.IsNullOrEmpty(table.fkStatusDetail)
                    ? UniConfigLoc.T("constraint.fk_invalid_status")
                    : table.fkStatusDetail;
            }
            else if (rangeBad)
            {
                statusText = string.IsNullOrEmpty(table.rangeStatusDetail)
                    ? UniConfigLoc.T("constraint.range_invalid_status")
                    : table.rangeStatusDetail;
            }
            else
            {
                statusText = string.IsNullOrEmpty(_status)
                    ? UniConfigLoc.T("ready")
                    : _status;
            }

            Color prev = GUI.contentColor;
            if (fkBad || rangeBad)
                GUI.contentColor = FkErrorText;
            GUILayout.Label(statusText, EditorStyles.miniLabel);
            GUI.contentColor = prev;

            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(_selectedModule))
                GUILayout.Label($"{UniConfigLoc.T("module")}: {_selectedModule}", EditorStyles.miniLabel);
            if (!string.IsNullOrEmpty(_selectedTable))
                GUILayout.Label($"  {UniConfigLoc.T("table")}: {_selectedTable}", EditorStyles.miniLabel);
            if (UniConfigEditorSettings.instance.autoSaveOnClose)
                GUILayout.Label($"  {UniConfigLoc.T("auto_save_on")}", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawVerticalSplitter()
        {
            Rect r = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandHeight(true), GUILayout.Width(1));
            EditorGUI.DrawRect(r, GridLine);
        }

        private void DrawGridTopDivider()
        {
            Rect split = GUILayoutUtility.GetRect(0f, 1f, GUILayout.ExpandWidth(true), GUILayout.Height(1f));
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(split, GridLine);
        }

        /// <returns>单元格数值发生变化。</returns>
        private bool DrawRangeCell(
            Rect rect,
            ConfigTable table,
            int row,
            ConfigField field,
            ConfigItem item,
            double rangeMin,
            double rangeMax)
        {
            const float dragWidth = 16f;
            Rect dragRect = new(rect.x, rect.y, Mathf.Min(dragWidth, rect.width), rect.height);
            Rect textRect = new(
                dragRect.xMax,
                rect.y,
                Mathf.Max(0f, rect.width - dragRect.width),
                rect.height);
            string controlName = "UniConfigRange_" + field.name + "_" + row;
            string stored = item.GetValue(field.name) ?? string.Empty;
            bool integer = ConstraintEvaluator.IsScalarNumeric(field.type, out bool isInteger) && isInteger;
            int id = GUIUtility.GetControlID("UniConfigRangeDrag".GetHashCode(), FocusType.Passive, dragRect);
            Event evt = Event.current;
            bool changed = false;
            bool dragging = _rangeDragActive && GUIUtility.hotControl == id;

            if (_rangeDragActive && GUIUtility.hotControl == 0)
            {
                _rangeDragActive = false;
                EditorGUIUtility.SetWantsMouseJumping(0);
            }

            switch (evt.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (evt.button == 0 && dragRect.Contains(evt.mousePosition))
                    {
                        if (_rangeEditKey == controlName)
                        {
                            changed |= CommitRangeInput(table, row, field, item, _rangeEditText, rangeMin, rangeMax, controlName);
                            stored = item.GetValue(field.name) ?? string.Empty;
                        }

                        _rangeEditKey = null;
                        GUIUtility.hotControl = id;
                        GUIUtility.keyboardControl = 0;
                        _rangeDragActive = true;
                        EditorGUIUtility.SetWantsMouseJumping(1);
                        bool parsedOk = ConstraintEvaluator.TryParseScalar(stored, out double parsed);
                        double start = parsedOk ? parsed : rangeMin;
                        _rangeDragValue = ConstraintEvaluator.ClampScalar(start, rangeMin, rangeMax, field.type);
                        if (parsedOk && _rangeDragValue != start)
                            changed |= CommitRangeValue(table, row, field, item, _rangeDragValue, null);
                        evt.Use();
                    }

                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        _rangeDragValue += ConstraintEvaluator.RangeDragDelta(
                            rangeMin, rangeMax, evt.delta.x, integer);
                        _rangeDragValue = ConstraintEvaluator.ClampScalar(
                            _rangeDragValue, rangeMin, rangeMax, field.type);
                        changed |= CommitRangeValue(table, row, field, item, _rangeDragValue, null);
                        evt.Use();
                    }

                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id && evt.button == 0)
                    {
                        GUIUtility.hotControl = 0;
                        _rangeDragActive = false;
                        EditorGUIUtility.SetWantsMouseJumping(0);
                        evt.Use();
                    }

                    break;
            }

            dragging = _rangeDragActive && GUIUtility.hotControl == id;
            stored = item.GetValue(field.name) ?? string.Empty;

            if (evt.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(dragRect, EditorGUIUtility.isProSkin
                    ? new Color(0.40f, 0.62f, 0.95f, dragging ? 0.75f : 0.45f)
                    : new Color(0.25f, 0.45f, 0.75f, dragging ? 0.55f : 0.35f));
            }

            GUI.Label(dragRect, "↔", _headerStyle);
            EditorGUIUtility.AddCursorRect(dragRect, MouseCursor.SlideArrow);

            bool editing = _rangeEditKey == controlName;
            string shown = stored;
            if (dragging)
                shown = ConstraintEvaluator.FormatScalar(_rangeDragValue, field.type);
            else if (editing)
                shown = _rangeEditText;

            if (evt.type == EventType.KeyDown && editing &&
                (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) &&
                string.Equals(GUI.GetNameOfFocusedControl(), controlName, StringComparison.Ordinal))
            {
                GUIUtility.keyboardControl = 0;
                EditorGUIUtility.editingTextField = false;
                evt.Use();
            }

            bool tintRange = !dragging && NumericExpression.ShouldTint(shown, field.type, editing);
            if (tintRange && evt.type == EventType.Repaint)
                EditorGUI.DrawRect(textRect, FkErrorCell);

            GUI.SetNextControlName(controlName);
            Color prevBg = GUI.backgroundColor;
            if (tintRange)
                GUI.backgroundColor = FkErrorCell;
            EditorGUI.BeginChangeCheck();
            string typed = EditorGUI.TextField(textRect, shown, _cellStyle);
            bool textChanged = EditorGUI.EndChangeCheck();
            GUI.backgroundColor = prevBg;
            bool focusedNow = string.Equals(GUI.GetNameOfFocusedControl(), controlName, StringComparison.Ordinal);

            if (dragging)
            {
                _rangeEditKey = null;
            }
            else if (textChanged && focusedNow)
            {
                RememberRangeEdit(controlName, textRect, table, row, field, rangeMin, rangeMax, typed);
                if (ConstraintEvaluator.TryParseScalar(typed, out double typedValue) &&
                    NumericExpression.FitsType(typedValue, field.type))
                {
                    double clamped = ConstraintEvaluator.ClampScalar(typedValue, rangeMin, rangeMax, field.type);
                    changed |= CommitRangeValue(table, row, field, item, clamped, controlName);
                    if (clamped != typedValue)
                        _rangeEditText = ConstraintEvaluator.FormatScalar(clamped, field.type);
                }
            }
            else if (editing && focusedNow)
            {
                _rangeEditScreenRect = GUIUtility.GUIToScreenRect(textRect);
            }
            else if (editing && !focusedNow)
            {
                changed |= CommitRangeInput(table, row, field, item, _rangeEditText, rangeMin, rangeMax, controlName);
                _rangeEditKey = null;
            }

            if (tintRange)
                DrawRectBorder(textRect, FkErrorBorder, 2f);

            return changed;
        }

        private void RememberRangeEdit(
            string controlName,
            Rect textRect,
            ConfigTable table,
            int row,
            ConfigField field,
            double rangeMin,
            double rangeMax,
            string text)
        {
            _rangeEditKey = controlName;
            _rangeEditText = text;
            _rangeEditScreenRect = GUIUtility.GUIToScreenRect(textRect);
            _rangeEditTable = table;
            _rangeEditRow = row;
            _rangeEditField = field;
            _rangeEditMin = rangeMin;
            _rangeEditMax = rangeMax;
        }

        private bool CommitRangeInput(
            ConfigTable table,
            int row,
            ConfigField field,
            ConfigItem item,
            string raw,
            double rangeMin,
            double rangeMax,
            string control)
        {
            if (item == null || string.IsNullOrWhiteSpace(raw))
                return false;
            NumericEvalStatus status = NumericExpression.Evaluate(raw, field.type, out object boxed, out _);
            if (status == NumericEvalStatus.Ok)
            {
                double number = Convert.ToDouble(boxed, System.Globalization.CultureInfo.InvariantCulture);
                double clamped = ConstraintEvaluator.ClampScalar(number, rangeMin, rangeMax, field.type);
                bool changed = CommitRangeValue(table, row, field, item, clamped, control);
                ClearNumericStatus(field.type);
                return changed;
            }

            if (string.Equals(item.GetValue(field.name), raw, StringComparison.Ordinal))
            {
                NoteNumericStatus(status, field.type);
                return false;
            }

            AssignCell(table, row, field.name, raw, control, true);
            NoteNumericStatus(status, field.type);
            return true;
        }

        private void FlushNumericEditsIfPointerOutside()
        {
            Vector2 screenMouse = GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
            if (_numericEdit != null && !_numericEdit.ScreenRect.Contains(screenMouse))
            {
                NumericEdit edit = _numericEdit;
                _numericEdit = null;
                ApplyNumericCommit(edit);
            }

            if (!string.IsNullOrEmpty(_rangeEditKey) && !_rangeEditScreenRect.Contains(screenMouse))
            {
                if (_rangeEditTable != null && _rangeEditField != null &&
                    _rangeEditRow >= 0 && _rangeEditTable.items != null &&
                    _rangeEditRow < _rangeEditTable.items.Count)
                {
                    if (CommitRangeInput(
                            _rangeEditTable,
                            _rangeEditRow,
                            _rangeEditField,
                            _rangeEditTable.items[_rangeEditRow],
                            _rangeEditText,
                            _rangeEditMin,
                            _rangeEditMax,
                            _rangeEditKey))
                        _dirty = true;
                }

                _rangeEditKey = null;
            }
        }

        private void EndNumericEditFrame()
        {
            string now = GUI.GetNameOfFocusedControl() ?? string.Empty;
            if (_numericEdit != null && !string.Equals(now, _numericEdit.ControlName, StringComparison.Ordinal))
            {
                bool keep = Event.current.type == EventType.MouseDown &&
                            _numericEdit.ScreenRect.width > 0f &&
                            _numericEdit.ScreenRect.Contains(GUIUtility.GUIToScreenPoint(Event.current.mousePosition));
                if (!keep)
                {
                    NumericEdit edit = _numericEdit;
                    _numericEdit = null;
                    ApplyNumericCommit(edit);
                }
            }

            if (_numericEditFrame != null)
                _numericEdit = _numericEditFrame;
            _numericEditFrame = null;
        }

        private void NoteNumericEdit(
            string control,
            ConfigTable table,
            int row,
            string fieldName,
            SupportableFieldType type,
            Rect fieldRect)
        {
            _numericEditFrame = new NumericEdit
            {
                ControlName = control,
                Table = table,
                Row = row,
                FieldName = fieldName,
                Type = type,
                ScreenRect = GUIUtility.GUIToScreenRect(fieldRect)
            };
        }

        private void ApplyNumericCommit(NumericEdit edit)
        {
            if (edit?.Table?.items == null || edit.Row < 0 || edit.Row >= edit.Table.items.Count)
                return;
            ConfigItem item = edit.Table.items[edit.Row];
            string raw = item.GetValue(edit.FieldName) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
                return;
            if (NumericExpression.TryGetCommittedText(raw, edit.Type, out string committed, out NumericEvalStatus status))
            {
                AssignCell(edit.Table, edit.Row, edit.FieldName, committed, edit.ControlName, true);
                ClearNumericStatus(edit.Type);
                Repaint();
                return;
            }

            if (status == NumericEvalStatus.Ok)
            {
                ClearNumericStatus(edit.Type);
                return;
            }

            NoteNumericStatus(status, edit.Type);
            Repaint();
        }

        private void ClearNumericStatus(SupportableFieldType type)
        {
            string overflow = UniConfigLoc.F("numeric.overflow", FieldUtils.GetDisplayName(type));
            if (_status == overflow || _status == UniConfigLoc.T("numeric.invalid"))
                _status = string.Empty;
        }

        private void NoteNumericStatus(NumericEvalStatus status, SupportableFieldType type)
        {
            _status = status == NumericEvalStatus.Overflow
                ? UniConfigLoc.F("numeric.overflow", FieldUtils.GetDisplayName(type))
                : UniConfigLoc.T("numeric.invalid");
        }

        private sealed class NumericEdit
        {
            public string ControlName;
            public ConfigTable Table;
            public int Row;
            public string FieldName;
            public SupportableFieldType Type;
            public Rect ScreenRect;
        }

        private bool CommitRangeValue(
            ConfigTable table,
            int row,
            ConfigField field,
            ConfigItem item,
            double value,
            string control)
        {
            string formatted = ConstraintEvaluator.FormatScalar(value, field.type);
            if (item == null || string.Equals(item.GetValue(field.name), formatted, StringComparison.Ordinal))
                return false;
            AssignCell(table, row, field.name, formatted, control, true);
            return true;
        }

        private void DrawCellBackground(Rect rect, Color color, bool border)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(rect, color);
            if (border)
            {
                EditorGUI.DrawRect(new Rect(rect.xMax - 1, rect.y, 1, rect.height), GridLine);
                EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1, rect.width, 1), GridLine);
            }
        }

        private static void DrawRectBorder(Rect rect, Color color, float thickness)
        {
            if (Event.current.type != EventType.Repaint) return;
            float t = Mathf.Max(1f, thickness);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, t), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - t, rect.width, t), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, t, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - t, rect.y, t, rect.height), color);
        }

        private static Rect Inset(Rect r, float pad)
        {
            return new Rect(r.x + pad, r.y + pad, r.width - pad * 2, r.height - pad * 2);
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
            {
                if (_rangePartStyle == null && _cellStyle != null)
                    _rangePartStyle = CreateRangePartStyle(_cellStyle);
                return;
            }

            _cellStyle = new GUIStyle(EditorStyles.textField)
            {
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(3, 3, 1, 1),
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft
            };
            _rangePartStyle = CreateRangePartStyle(_cellStyle);

            _headerStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10
            };
            _columnTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Clip,
                padding = new RectOffset(4, 4, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };

            _colMoveLeft = TightColumnMoveStyle(EditorStyles.miniButtonLeft);
            _colMoveMid = TightColumnMoveStyle(EditorStyles.miniButtonMid);
            _colMoveRight = TightColumnMoveStyle(EditorStyles.miniButtonRight);

            _rowDeleteStyle = new GUIStyle(EditorStyles.miniButton)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            Color deleteRed = new(0.86f, 0.28f, 0.28f);
            _rowDeleteStyle.normal.textColor = deleteRed;
            _rowDeleteStyle.hover.textColor = deleteRed;
            _rowDeleteStyle.active.textColor = deleteRed;
            _rowDeleteStyle.focused.textColor = deleteRed;

            _treeItemStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(2, 2, 0, 0),
                fontSize = 12
            };

            _paneTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(6, 4, 4, 2)
            };

            _stylesReady = true;
        }

        private static GUIStyle CreateRangePartStyle(GUIStyle basis)
        {
            return new GUIStyle(basis)
            {
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(2, 2, 1, 1)
            };
        }

        private static GUIStyle TightColumnMoveStyle(GUIStyle source)
        {
            return new GUIStyle(source)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Clip
            };
        }

        #endregion

        #region Selection / CRUD

        private ConfigModule CurrentModule()
        {
            return string.IsNullOrEmpty(_selectedModule) ? null : EditorConfigMgr.GetModule(_selectedModule);
        }

        private ConfigTable CurrentTable()
        {
            return CurrentModule()?.FindTable(_selectedTable);
        }

        private void SelectModule(string moduleName, bool toggleExpand)
        {
            _selectedModule = moduleName;
            _selectedTable = null;

            if (toggleExpand)
            {
                if (_expandedModules.Contains(moduleName))
                    _expandedModules.Remove(moduleName);
                else
                    _expandedModules.Add(moduleName);
            }
            else
            {
                _expandedModules.Add(moduleName);
            }

            PersistUiState();
            GUI.FocusControl(null);
            Repaint();
        }

        private void SelectTable(string moduleName, string tableName)
        {
            CommitExtensionRangeEdit();
            ClearExtensionRangeEdit();
            _selectedModule = moduleName;
            _selectedTable = tableName;
            _expandedModules.Add(moduleName);
            _dataPageIndex = 0;
            _curveCells.Clear();
            CancelHeaderEdit();
            CancelHeaderDrag();
            CancelRowDrag();
            _headerRemarkField = -1;
            ClearGridFocus();

            ConfigTable table = EditorConfigMgr.GetModule(moduleName)?.FindTable(tableName);
            RequestLoadCurrentTable(table);
            PersistUiState();
            Repaint();
        }

        private static void EnsureItemFields(ConfigTable table)
        {
            foreach (ConfigItem item in table.items)
            foreach (ConfigField field in table.fields)
                if (!item.fieldData.ContainsKey(field.name))
                    item.SetValue(field.name, FieldUtils.GetDefaultCellString(field));
        }

        /// <summary>
        /// 扩展类型 Range：<c>min ~ max</c>，两侧是独立输入框。
        /// </summary>
        private void DrawExtensionRangeCell(Rect rect, ConfigTable table, int row, ConfigField field, ConfigItem item)
        {
            const float tildeWidth = 16f;
            float half = Mathf.Max(0f, (rect.width - tildeWidth) * 0.5f);
            Rect minRect = new(rect.x, rect.y, half, rect.height);
            Rect tilde = new(minRect.xMax, rect.y, tildeWidth, rect.height);
            Rect maxRect = new(tilde.xMax, rect.y, half, rect.height);

            string stored = item.GetValue(field.name) ?? string.Empty;
            FieldUtils.SplitRangeCell(stored, out string storedMin, out string storedMax);
            string minName = CellControlName(row, field.name) + "#min";
            string maxName = CellControlName(row, field.name) + "#max";
            bool editingMin = _extRangeKey == minName && ReferenceEquals(_extRangeTable, table);
            bool editingMax = _extRangeKey == maxName && ReferenceEquals(_extRangeTable, table);

            GUIStyle partStyle = _rangePartStyle ?? _cellStyle ?? EditorStyles.textField;
            GUI.SetNextControlName(minName);
            EditorGUI.BeginChangeCheck();
            string minTyped = EditorGUI.TextField(minRect, (editingMin ? _extRangeText : storedMin) ?? string.Empty, partStyle);
            bool minChanged = EditorGUI.EndChangeCheck();
            GUI.Label(tilde, "~", _headerStyle);
            GUI.SetNextControlName(maxName);
            EditorGUI.BeginChangeCheck();
            string maxTyped = EditorGUI.TextField(maxRect, (editingMax ? _extRangeText : storedMax) ?? string.Empty, partStyle);
            bool maxChanged = EditorGUI.EndChangeCheck();

            string focused = GUI.GetNameOfFocusedControl() ?? string.Empty;
            if (minChanged && string.Equals(focused, minName, StringComparison.Ordinal))
            {
                RememberExtensionRangeEdit(minName, table, row, field, false, minTyped);
                TryWriteExtensionRange(minTyped, storedMax, false);
            }
            else if (maxChanged && string.Equals(focused, maxName, StringComparison.Ordinal))
            {
                RememberExtensionRangeEdit(maxName, table, row, field, true, maxTyped);
                TryWriteExtensionRange(storedMin, maxTyped, false);
            }
        }

        private void RememberExtensionRangeEdit(string control, ConfigTable table, int row, ConfigField field,
            bool maxSide, string text)
        {
            _extRangeKey = control;
            _extRangeTable = table;
            _extRangeRow = row;
            _extRangeField = field;
            _extRangeMax = maxSide;
            _extRangeText = text ?? string.Empty;
        }

        private void TryWriteExtensionRange(string minText, string maxText, bool relax)
        {
            if (_extRangeTable == null || _extRangeField == null)
                return;
            if (!FieldUtils.TryParseRangeNumber(minText, relax, out float min) ||
                !FieldUtils.TryParseRangeNumber(maxText, relax, out float max))
                return;

            AssignCell(_extRangeTable, _extRangeRow, _extRangeField.name, FieldUtils.FormatRangeCell(min, max),
                _extRangeKey, !_extRangeTable.misc);
        }

        private void FlushExtensionRangeEditIfUnfocused()
        {
            if (string.IsNullOrEmpty(_extRangeKey))
                return;
            string focused = GUI.GetNameOfFocusedControl() ?? string.Empty;
            if (string.Equals(focused, _extRangeKey, StringComparison.Ordinal))
                return;
            CommitExtensionRangeEdit();
            ClearExtensionRangeEdit();
        }

        private void CommitExtensionRangeEdit()
        {
            if (string.IsNullOrEmpty(_extRangeKey) || _extRangeTable == null || _extRangeField == null)
                return;
            if (_extRangeTable.items == null || _extRangeRow < 0 || _extRangeRow >= _extRangeTable.items.Count)
                return;

            ConfigItem item = _extRangeTable.items[_extRangeRow];
            if (item == null)
                return;

            FieldUtils.SplitRangeCell(item.GetValue(_extRangeField.name), out string storedMin, out string storedMax);
            string minText = _extRangeMax ? storedMin : _extRangeText;
            string maxText = _extRangeMax ? _extRangeText : storedMax;
            TryWriteExtensionRange(minText, maxText, true);
        }

        private void ClearExtensionRangeEdit()
        {
            _extRangeKey = null;
            _extRangeText = null;
            _extRangeTable = null;
            _extRangeRow = -1;
            _extRangeField = null;
            _extRangeMax = false;
        }

        /// <summary>
        /// Color / Color32 用调色板，AnimationCurve 用曲线编辑器。解析失败时返回 false，交给文本框。
        /// </summary>
        private bool DrawPaletteOrCurveCell(Rect fieldRect, ConfigTable table, int row, ConfigField field, ConfigItem item)
        {
            if (field.type == SupportableFieldType.Color || field.type == SupportableFieldType.Color32)
            {
                string raw = item.GetValue(field.name);
                if (!FieldUtils.TryGetCellColor(raw, field.type, out Color current))
                    return false;

                EditorGUI.BeginChangeCheck();
                Color next = EditorGUI.ColorField(fieldRect, GUIContent.none, current, true, true, false);
                if (EditorGUI.EndChangeCheck())
                {
                    string formatted = FieldUtils.FormatColorCell(next);
                    if (!string.Equals(formatted, raw, StringComparison.OrdinalIgnoreCase))
                        AssignCell(table, row, field.name, formatted, null, true);
                }

                return true;
            }

            if (field.type != SupportableFieldType.AnimationCurve)
                return false;

            string curveRaw = item.GetValue(field.name) ?? string.Empty;
            string key = table.moduleName + "\n" + table.tableName + "\n" + row + "\n" + field.name;
            if (!_curveCells.TryGetValue(key, out CurveCellState state) ||
                !string.Equals(state.SyncedText, curveRaw, StringComparison.Ordinal))
            {
                AnimationCurve parsed;
                try
                {
                    parsed = (AnimationCurve)FieldUtils.ToValue(curveRaw, field);
                }
                catch (FormatException)
                {
                    return false;
                }

                state = new CurveCellState
                {
                    Curve = parsed,
                    SyncedText = curveRaw,
                    Rendered = FieldUtils.FormatAnimationCurve(parsed)
                };
                _curveCells[key] = state;
            }

            AnimationCurve edited = EditorGUI.CurveField(fieldRect, state.Curve);
            if (edited == null)
                edited = new AnimationCurve();
            state.Curve = edited;
            string now = FieldUtils.FormatAnimationCurve(edited);
            if (!string.Equals(now, state.Rendered, StringComparison.Ordinal))
            {
                AssignCell(table, row, field.name, now, null, true);
                state.SyncedText = now;
                state.Rendered = now;
            }

            return true;
        }

        private sealed class CurveCellState
        {
            public AnimationCurve Curve;
            public string SyncedText;
            public string Rendered;
        }

        /// <summary>
        /// 杂项表的 type / value 格。name 列返回 false，走普通文本框。
        /// </summary>
        private bool DrawMiscSpecialCell(Rect fieldRect, ConfigTable table, int row, ConfigField field, ConfigItem item)
        {
            if (field.name == MiscTableSchema.TypeField)
            {
                string typeText = item.GetValue(MiscTableSchema.TypeField);
                string label = MiscTableSchema.TryParseType(typeText, out ConfigField parsed)
                    ? FieldUtils.GetTypeButtonLabel(parsed)
                    : string.IsNullOrEmpty(typeText)
                        ? SupportableFieldType.Int32.ToString()
                        : typeText;
                if (EditorGUI.DropdownButton(fieldRect, new GUIContent(label), FocusType.Keyboard))
                {
                    ConfigField temp = parsed ??
                                       new ConfigField(MiscTableSchema.ValueField, SupportableFieldType.Int32);
                    ConfigItem captured = item;
                    int capturedRow = row;
                    ConfigTable capturedTable = table;
                    FieldUtils.ShowTypeDropdownMenu(fieldRect, temp, () =>
                    {
                        string oldType = captured.GetValue(MiscTableSchema.TypeField) ?? string.Empty;
                        string oldValue = captured.GetValue(MiscTableSchema.ValueField) ?? string.Empty;
                        string newType = MiscTableSchema.FormatType(temp);
                        string newValue = FieldUtils.GetDefaultCellString(temp);
                        _history.BeginCellBatch(capturedTable, capturedRow);
                        try
                        {
                            captured.SetValue(MiscTableSchema.TypeField, newType);
                            _history.RecordCell(capturedTable, capturedRow, MiscTableSchema.TypeField, oldType,
                                newType, null);
                            captured.SetValue(MiscTableSchema.ValueField, newValue);
                            _history.RecordCell(capturedTable, capturedRow, MiscTableSchema.ValueField, oldValue,
                                newValue, null);
                        }
                        finally
                        {
                            _history.EndCellBatch();
                        }

                        _dirty = true;
                        Repaint();
                    });
                }

                return true;
            }

            if (field.name != MiscTableSchema.ValueField)
                return false;

            if (!MiscTableSchema.TryParseType(item.GetValue(MiscTableSchema.TypeField), out ConfigField valueField))
            {
                EditorGUI.HelpBox(fieldRect, UniConfigLoc.T("misc_type_invalid"), MessageType.Error);
                return true;
            }

            valueField.name = MiscTableSchema.ValueField;
            if (valueField.IsEnum)
            {
                DrawEnumCell(fieldRect, table, row, valueField, item);
                return true;
            }

            if (valueField.type == SupportableFieldType.Range)
            {
                DrawExtensionRangeCell(fieldRect, table, row, valueField, item);
                return true;
            }

            if (DrawPaletteOrCurveCell(fieldRect, table, row, valueField, item))
                return true;

            bool scalar = ConstraintEvaluator.IsScalarNumeric(valueField.type, out _);
            string control = CellControlName(row, field.name);
            string raw = item.GetValue(MiscTableSchema.ValueField);
            bool focused = string.Equals(GUI.GetNameOfFocusedControl(), control, StringComparison.Ordinal);
            bool tint = scalar && NumericExpression.ShouldTint(raw, valueField.type, focused);
            if (tint && Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(fieldRect, FkErrorCell);

            Color prevBg = GUI.backgroundColor;
            if (tint)
                GUI.backgroundColor = FkErrorCell;
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.TextField(fieldRect, raw, _cellStyle);
            GUI.backgroundColor = prevBg;
            if (EditorGUI.EndChangeCheck())
                AssignCell(table, row, MiscTableSchema.ValueField, value, control, false);

            focused = string.Equals(GUI.GetNameOfFocusedControl(), control, StringComparison.Ordinal);
            if (scalar && focused)
                NoteNumericEdit(control, table, row, MiscTableSchema.ValueField, valueField.type, fieldRect);
            if (scalar && NumericExpression.ShouldTint(item.GetValue(MiscTableSchema.ValueField), valueField.type,
                    focused))
                DrawRectBorder(fieldRect, FkErrorBorder, 2f);

            return true;
        }

        /// <returns>绘制成功返回 true；类型无效时已画出错误提示并返回 false。</returns>
        private bool DrawEnumCell(Rect fieldRect, ConfigTable table, int row, ConfigField field, ConfigItem item)
        {
            if (!EnumTypeUtil.TryResolve(field.enumTypeFullName, out _, out string enumError))
            {
                EditorGUI.HelpBox(fieldRect, enumError, MessageType.Error);
                return false;
            }

            string current = item.GetValue(field.name);
            if (EnumTypeUtil.IsFlags(field.enumTypeFullName))
            {
                Enum currentEnum;
                try
                {
                    currentEnum = (Enum)EnumTypeUtil.ParseValue(field.enumTypeFullName, current);
                }
                catch (Exception ex)
                {
                    EditorGUI.HelpBox(fieldRect, ex.Message, MessageType.Error);
                    return false;
                }

                EditorGUI.BeginChangeCheck();
                Enum next = EditorGUI.EnumFlagsField(fieldRect, currentEnum);
                if (EditorGUI.EndChangeCheck() && !Equals(next, currentEnum))
                    AssignCell(table, row, field.name, next.ToString(), null, true);

                return true;
            }

            string[] enumNames;
            try
            {
                enumNames = EnumTypeUtil.GetNames(field.enumTypeFullName);
            }
            catch (Exception ex)
            {
                EditorGUI.HelpBox(fieldRect, ex.Message, MessageType.Error);
                return false;
            }

            if (enumNames == null || enumNames.Length == 0)
            {
                EditorGUI.HelpBox(fieldRect, "enum empty", MessageType.Warning);
                return false;
            }

            int enumIndex = IndexOfName(enumNames, current);
            if (enumIndex < 0)
            {
                enumIndex = IndexOfName(enumNames, FieldUtils.GetDefaultCellString(field));
                if (enumIndex < 0) enumIndex = 0;
            }

            EditorGUI.BeginChangeCheck();
            int newEnumIndex = EditorGUI.Popup(fieldRect, enumIndex, enumNames);
            if (EditorGUI.EndChangeCheck() && newEnumIndex >= 0 && newEnumIndex < enumNames.Length)
                AssignCell(table, row, field.name, enumNames[newEnumIndex], null, true);

            return true;
        }

        private void OnEnumCellChanged(ConfigTable table, int row)
        {
            ConstraintEvaluator.RecalculateRowFormulas(table, row);
            table.MarkFkValidationDirty();
            ConstraintEvaluator.EnsureForeignKeyState(table);
            _dirty = true;
        }

        private static int IndexOfName(string[] names, string value)
        {
            if (names == null || string.IsNullOrEmpty(value)) return -1;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], value, StringComparison.Ordinal))
                    return i;
            }

            return -1;
        }

        private void AddField(ConfigTable table, int insertIndex = -1)
        {
            if (table == null || table.misc || table.fields == null)
                return;
            CancelHeaderDrag();
            if (_headerEditField >= 0)
                CommitHeaderEdit(table);
            _history.Break();

            string baseName = "field";
            string name = baseName;
            int index = 1;
            while (table.GetFieldIndex(name) >= 0)
            {
                name = baseName + index;
                index++;
            }

            ConfigField created = new(name, SupportableFieldType.Int32);
            int newIndex;
            if (insertIndex < 0 || insertIndex >= table.fields.Count)
            {
                table.fields.Add(created);
                newIndex = table.fields.Count - 1;
            }
            else
            {
                table.fields.Insert(insertIndex, created);
                newIndex = insertIndex;
            }

            if (table.items != null)
            {
                string defaultValue = FieldUtils.GetDefaultCellString(created);
                foreach (ConfigItem item in table.items)
                    item.SetValue(name, defaultValue);
            }

            _searchColumns.Add(name);
            _visibleColumns.Add(name);
            SaveVisibleColumns(table);
            _dirty = true;
            MarkSearchDirty();
            BeginHeaderRename(table, newIndex, true);
            if (newIndex >= table.fields.Count - 1)
                _remarkListScroll.y = float.MaxValue;
            ScrollFieldIntoView(table, newIndex);
        }

        private void DeleteSingleField(ConfigTable table, string fieldName)
        {
            if (table == null || table.misc || string.IsNullOrEmpty(fieldName))
                return;
            int index = table.GetFieldIndex(fieldName);
            if (index < 0)
                return;
            if (UniConfigEditorSettings.instance.IsAutoRowIdField(fieldName))
            {
                EditorUtility.DisplayDialog(UniConfigLoc.T("delete_col.title"),
                    UniConfigLoc.T("delete_col.id_locked"), UniConfigLoc.T("ok"));
                return;
            }

            string message = UniConfigLoc.F("delete_col.confirm", 1, fieldName);
            if (ConstraintEvaluator.FieldHasConstraint(table, fieldName))
                message += "\n\n" + UniConfigLoc.F("delete_col.constraints", fieldName);
            if (!EditorUtility.DisplayDialog(UniConfigLoc.T("delete_col.title"), message,
                    UniConfigLoc.T("delete"), UniConfigLoc.T("cancel")))
                return;

            DeleteTrackedColumns(table, new List<string> { fieldName });
        }

        private static void RenameField(ConfigTable table, string oldName, string newName)
        {
            foreach (ConfigItem item in table.items)
            {
                string value = item.GetValue(oldName);
                item.fieldData.Remove(oldName);
                item.SetValue(newName, value);
            }

            ConstraintEvaluator.RetargetFieldName(table, oldName, newName);
        }

        private static void RemoveField(ConfigTable table, string fieldName)
        {
            int index = table.GetFieldIndex(fieldName);
            if (index < 0) return;
            table.fields.RemoveAt(index);
            foreach (ConfigItem item in table.items)
                item.fieldData.Remove(fieldName);
            ConstraintEvaluator.RemoveConstraintsOnField(table, fieldName);
            UniConfigEditorSettings.instance.RemoveColumnWidth(table.moduleName, table.tableName, fieldName);
        }

        private static void SwapFields(ConfigTable table, int a, int b)
        {
            ConfigField tmp = table.fields[a];
            table.fields[a] = table.fields[b];
            table.fields[b] = tmp;
        }

        private static void MoveField(ConfigTable table, int from, int finalIndex)
        {
            if (table?.fields == null || from < 0 || from >= table.fields.Count || from == finalIndex)
                return;
            ConfigField field = table.fields[from];
            table.fields.RemoveAt(from);
            finalIndex = Mathf.Clamp(finalIndex, 0, table.fields.Count);
            table.fields.Insert(finalIndex, field);
        }

        private int RegisterHistoryStep(string label)
        {
            if (_undoAnchor == null || _handlingUnityUndo)
                return -1;

            string name = "UniConfig/" + (label ?? string.Empty);
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(_undoAnchor, name);
            _undoAnchor.Bump();
            EditorUtility.SetDirty(_undoAnchor);
            Undo.SetCurrentGroupName(name);
            Undo.FlushUndoRecordObjects();
            return Undo.GetCurrentGroup();
        }

        private void DiscardHistoryStep()
        {
            if (_undoAnchor == null || _handlingUnityUndo || Undo.isProcessing)
                return;
            string name = Undo.GetCurrentGroupName();
            if (string.IsNullOrEmpty(name) || !name.StartsWith("UniConfig/", StringComparison.Ordinal))
                return;

            _handlingUnityUndo = true;
            try
            {
                Undo.RevertAllInCurrentGroup();
            }
            finally
            {
                _handlingUnityUndo = false;
            }
        }

        private void ClearHistorySteps()
        {
            if (_undoAnchor != null && !_handlingUnityUndo)
                Undo.ClearUndo(_undoAnchor);
        }

        private void OnUnityUndoRedo(in UndoRedoInfo info)
        {
            if (_handlingUnityUndo || this == null)
                return;
            if (string.IsNullOrEmpty(info.undoName) ||
                !info.undoName.StartsWith("UniConfig/", StringComparison.Ordinal))
                return;

            _handlingUnityUndo = true;
            bool failed = false;
            try
            {
                PrepareHistoryUndoUi();
                bool applied = info.isRedo
                    ? _history.TryRedoGroup(info.undoGroup, out string label)
                    : _history.TryUndoGroup(info.undoGroup, out label);
                if (!applied)
                    return;
                _status = string.IsNullOrEmpty(label)
                    ? UniConfigLoc.T(info.isRedo ? "status.redo_empty" : "status.undo_empty")
                    : UniConfigLoc.F(info.isRedo ? "status.redo" : "status.undo", label);
            }
            catch (Exception ex)
            {
                failed = true;
                _status = ex.Message;
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("UniConfig", ex.Message, UniConfigLoc.T("ok"));
            }
            finally
            {
                _handlingUnityUndo = false;
                Repaint();
            }

            if (failed)
                _history.Break();
        }

        private void PrepareHistoryUndoUi()
        {
            _suppressCellWrite = 4;
            CancelHeaderDrag();
            CancelRowDrag();
            if (_rangeDragActive)
            {
                _rangeDragActive = false;
                EditorGUIUtility.SetWantsMouseJumping(0);
            }

            _numericEdit = null;
            _numericEditFrame = null;
            _rangeEditKey = null;
            ClearExtensionRangeEdit();
            CancelRename();
            CancelHeaderEdit();
            GUIUtility.keyboardControl = 0;
            GUIUtility.hotControl = 0;
            EditorGUIUtility.editingTextField = false;
        }

        private void OnHistoryApplied()
        {
            _dirty = true;
            MarkSearchDirty();
            Repaint();
        }

        private void AssignCell(ConfigTable table, int row, string fieldName, string newValue, string control,
            bool refreshDerived)
        {
            if (table?.items == null || row < 0 || row >= table.items.Count || string.IsNullOrEmpty(fieldName))
                return;
            ConfigItem item = table.items[row];
            if (item == null)
                return;

            string oldValue = item.GetValue(fieldName) ?? string.Empty;
            newValue ??= string.Empty;
            if (_suppressCellWrite > 0 ||
                string.Equals(oldValue, newValue, StringComparison.Ordinal))
                return;

            item.SetValue(fieldName, newValue);
            _history.RecordCell(table, row, fieldName, oldValue, newValue, control);
            if (refreshDerived)
                OnEnumCellChanged(table, row);
            else
                _dirty = true;
        }

        private void RefreshHistoryRow(ConfigTable table, int row)
        {
            if (table == null)
                return;
            if (table.items != null)
            {
                if (row < 0)
                {
                    for (int i = 0; i < table.items.Count; i++)
                        ConstraintEvaluator.RecalculateRowFormulas(table, i);
                }
                else if (row < table.items.Count)
                {
                    ConstraintEvaluator.RecalculateRowFormulas(table, row);
                }
            }

            table.MarkFkValidationDirty();
            ConstraintEvaluator.EnsureForeignKeyState(table);
            if (row >= 0 && CurrentTable() == table)
            {
                int pageSize = Mathf.Max(1, GetPageSize(table));
                SetDataPageIndex(row / pageSize);
            }
        }

        private void FocusHistory(string moduleName, string tableName, bool changeTable)
        {
            if (string.IsNullOrEmpty(moduleName))
            {
                _selectedModule = null;
                _selectedTable = null;
                _renameSyncKey = null;
                PersistUiState();
                return;
            }

            string nextTable = changeTable
                ? (string.IsNullOrEmpty(tableName) ? null : tableName)
                : _selectedTable;
            bool same = string.Equals(_selectedModule, moduleName, StringComparison.Ordinal) &&
                        string.Equals(_selectedTable ?? string.Empty, nextTable ?? string.Empty, StringComparison.Ordinal);
            _selectedModule = moduleName;
            _expandedModules.Add(moduleName);
            if (changeTable)
                _selectedTable = nextTable;

            if (!same)
            {
                CancelHeaderEdit();
                CancelHeaderDrag();
                CancelRowDrag();
                _curveCells.Clear();
                _gridScroll = Vector2.zero;
                _dataPageIndex = 0;
                _headerRemarkField = -1;
                if (string.IsNullOrEmpty(_selectedTable))
                {
                    _renameSyncKey = null;
                }
                else
                {
                    ConfigTable table = EditorConfigMgr.GetModule(moduleName)?.FindTable(_selectedTable);
                    if (table != null)
                    {
                        ResetColumnSelections(table);
                        RequestLoadCurrentTable(table);
                    }

                    _renameSyncKey = moduleName + "/" + _selectedTable;
                }
            }

            PersistUiState();
        }

        private void ClearHistorySelection(string moduleName, string tableName)
        {
            if (string.IsNullOrEmpty(tableName))
            {
                _expandedModules.Remove(moduleName);
                if (string.Equals(_selectedModule, moduleName, StringComparison.Ordinal))
                {
                    _selectedModule = null;
                    _selectedTable = null;
                }
            }
            else if (string.Equals(_selectedModule, moduleName, StringComparison.Ordinal) &&
                     string.Equals(_selectedTable, tableName, StringComparison.Ordinal))
            {
                _selectedTable = null;
            }

            _renameSyncKey = null;
            PersistUiState();
        }

        private void RetargetHistoryNames(string fromModule, string toModule, string fromTable, string toTable)
        {
            if (!string.IsNullOrEmpty(fromModule) &&
                !string.Equals(fromModule, toModule, StringComparison.Ordinal) &&
                _expandedModules.Remove(fromModule))
                _expandedModules.Add(toModule);

            if (string.Equals(_selectedModule, fromModule, StringComparison.Ordinal))
                _selectedModule = toModule;

            if (!string.IsNullOrEmpty(fromTable) &&
                string.Equals(_selectedModule, toModule, StringComparison.Ordinal) &&
                string.Equals(_selectedTable, fromTable, StringComparison.Ordinal))
                _selectedTable = toTable;

            _renameSyncKey = null;
            PersistUiState();
        }

        private void ShowHistoryColumn(ConfigTable table, string name, bool search, bool visible)
        {
            if (table == null || string.IsNullOrEmpty(name))
                return;
            if (CurrentTable() == table)
            {
                if (search)
                    _searchColumns.Add(name);
                if (visible)
                {
                    _visibleColumns.Add(name);
                    SaveVisibleColumns(table);
                }

                return;
            }

            if (!visible ||
                !UniConfigEditorSettings.instance.TryGetVisibleColumns(
                    table.moduleName, table.tableName, out List<string> columns) ||
                columns.Contains(name))
                return;

            columns.Add(name);
            UniConfigEditorSettings.instance.SetVisibleColumns(table.moduleName, table.tableName, columns);
        }

        private void HideHistoryColumn(ConfigTable table, string name)
        {
            if (table == null || string.IsNullOrEmpty(name))
                return;
            if (CurrentTable() == table)
            {
                _searchColumns.Remove(name);
                _visibleColumns.Remove(name);
                _columnsToDelete.Remove(name);
                SaveVisibleColumns(table);
                return;
            }

            if (!UniConfigEditorSettings.instance.TryGetVisibleColumns(
                    table.moduleName, table.tableName, out List<string> columns) ||
                !columns.Remove(name))
                return;

            UniConfigEditorSettings.instance.SetVisibleColumns(table.moduleName, table.tableName, columns);
        }

        private void DeleteTrackedColumns(ConfigTable table, List<string> names)
        {
            if (table?.fields == null || names == null || names.Count == 0)
                return;

            var indexes = new List<int>();
            for (int i = 0; i < names.Count; i++)
            {
                int index = table.GetFieldIndex(names[i]);
                if (index >= 0)
                    indexes.Add(index);
            }

            if (indexes.Count == 0)
                return;
            indexes.Sort();

            var snaps = new List<ConfigEditHistory.ColumnSnapshot>(indexes.Count);
            for (int i = 0; i < indexes.Count; i++)
                snaps.Add(CaptureColumn(table, indexes[i]));
            _history.RecordColumnsDeleted(table, snaps, UniConfigLoc.T("edit.delete_column"));

            if (_headerEditField >= 0)
            {
                int next = ShiftRemovedIndex(_headerEditField, indexes, true);
                if (next < 0)
                    CancelHeaderEdit();
                else
                    _headerEditField = next;
            }

            _headerRemarkField = ShiftRemovedIndex(_headerRemarkField, indexes, true);
            _remarkFieldIndex = ShiftRemovedIndex(_remarkFieldIndex, indexes, false);
            CancelHeaderDrag();

            for (int i = indexes.Count - 1; i >= 0; i--)
            {
                string fieldName = table.fields[indexes[i]].name;
                RemoveField(table, fieldName);
                _searchColumns.Remove(fieldName);
                _visibleColumns.Remove(fieldName);
                _columnsToDelete.Remove(fieldName);
            }

            table.MarkFkValidationDirty();
            ConstraintEvaluator.EnsureForeignKeyState(table);
            _dirty = true;
            _status = UniConfigLoc.F("status.cols_deleted", indexes.Count);
            SaveVisibleColumns(table);
            MarkSearchDirty();
            Repaint();
        }

        private ConfigEditHistory.ColumnSnapshot CaptureColumn(ConfigTable table, int index)
        {
            ConfigField field = table.fields[index];
            var snap = new ConfigEditHistory.ColumnSnapshot
            {
                Index = index,
                Field = field,
                Width = UniConfigEditorSettings.instance.GetColumnWidth(table.moduleName, table.tableName, field.name),
                InSearch = _searchColumns.Contains(field.name),
                Visible = _visibleColumns.Contains(field.name),
                Constraints = new List<FieldConstraint>(),
                ConstraintIndexes = new List<int>()
            };
            if (table.constraints != null)
            {
                for (int i = 0; i < table.constraints.Count; i++)
                {
                    FieldConstraint constraint = table.constraints[i];
                    if (constraint == null ||
                        !string.Equals(constraint.targetField, field.name, StringComparison.Ordinal))
                        continue;
                    snap.Constraints.Add(constraint);
                    snap.ConstraintIndexes.Add(i);
                }
            }

            int count = table.items == null ? 0 : table.items.Count;
            snap.Values = new string[count];
            for (int i = 0; i < count; i++)
                snap.Values[i] = table.items[i]?.GetValue(field.name) ?? string.Empty;
            return snap;
        }

        private static int ShiftRemovedIndex(int index, List<int> removedSorted, bool drop)
        {
            if (index < 0)
                return index;
            int shift = 0;
            for (int i = 0; i < removedSorted.Count; i++)
            {
                int removed = removedSorted[i];
                if (removed == index)
                    return drop ? -1 : Math.Max(0, index - shift - 1);
                if (removed < index)
                    shift++;
            }

            return index - shift;
        }

        private void TryAction(Action action)
        {
            try
            {
                action();
                Repaint();
            }
            catch (EnumRepairDeferredException ex)
            {
                _status = ex.Message;
                EditorUtility.DisplayDialog("UniConfig", ex.Message, UniConfigLoc.T("ok"));
            }
            catch (Exception ex)
            {
                _status = ex.Message;
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("UniConfig", ex.Message, UniConfigLoc.T("ok"));
            }
        }

        private static string GetExporterLabel(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return fullName;
            int dot = fullName.LastIndexOf('.');
            return dot >= 0 ? fullName.Substring(dot + 1) : fullName;
        }

        private static readonly Dictionary<string, Texture2D> IconCache = new();
        private static MethodInfo _loadIconMethod;

        private static GUIContent Content(string text, string tooltip, params string[] icons)
        {
            Texture2D icon = LoadIcon(icons);
            return new GUIContent(text ?? string.Empty, icon, tooltip ?? string.Empty);
        }

        private static Texture2D LoadIcon(params string[] names)
        {
            if (names == null) return null;
            foreach (string name in names)
            {
                if (string.IsNullOrEmpty(name)) continue;
                if (IconCache.TryGetValue(name, out Texture2D cached))
                {
                    if (cached != null) return cached;
                    continue;
                }

                Texture2D tex = TryLoadIconInternal(name) ?? EditorGUIUtility.FindTexture(name);
                IconCache[name] = tex;
                if (tex != null) return tex;
            }

            return null;
        }

        private static Texture2D TryLoadIconInternal(string name)
        {
            _loadIconMethod ??= typeof(EditorGUIUtility).GetMethod(
                "LoadIcon",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                new[] { typeof(string) },
                null);

            if (_loadIconMethod == null) return null;
            try
            {
                return _loadIconMethod.Invoke(null, new object[] { name }) as Texture2D;
            }
            catch
            {
                return null;
            }
        }

        #endregion
    }
}