#region

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

#endregion

namespace UniConfig.Editor
{
    public sealed class UniConfigSettingsWindow : EditorWindow
    {
        private ReorderableList _enumReorderableList;
        private Vector2 _scroll;
        private bool _capturingHotkey;

        private void OnEnable()
        {
            UniConfigEditorSettings settings = UniConfigEditorSettings.instance;
            settings.EnsureDefaultRowColorTags();
            settings.EnsureEditorHotkeyDefaults();
            settings.EnsureLlmAgentDeleteDefaults();
            settings.EnsureLlmAgentPortDefault();
            RebuildEnumList();
        }

        private void RebuildEnumList()
        {
            UniConfigEditorSettings settings = UniConfigEditorSettings.instance;
            settings.customEnumTypeFullNames ??= new List<string>();

            _enumReorderableList = new ReorderableList(
                settings.customEnumTypeFullNames,
                typeof(string),
                draggable: true,
                displayHeader: false,
                displayAddButton: true,
                displayRemoveButton: true);

            _enumReorderableList.drawHeaderCallback = rect =>
            {
                EditorGUI.LabelField(rect, UniConfigLoc.T("settings.enums"));
            };

            _enumReorderableList.elementHeight = EditorGUIUtility.singleLineHeight + 2f;
            _enumReorderableList.drawElementCallback = (rect, index, active, focused) =>
            {
                if (index < 0 || index >= settings.customEnumTypeFullNames.Count)
                    return;

                rect.y += 1f;
                rect.height = EditorGUIUtility.singleLineHeight;
                EditorGUI.BeginChangeCheck();
                string value = EditorGUI.TextField(rect, settings.customEnumTypeFullNames[index] ?? string.Empty);
                if (EditorGUI.EndChangeCheck())
                {
                    settings.customEnumTypeFullNames[index] = value;
                    MarkEnumsDirty(settings);
                }
            };

            _enumReorderableList.onAddCallback = _ =>
            {
                settings.customEnumTypeFullNames.Add(string.Empty);
                MarkEnumsDirty(settings);
            };

            _enumReorderableList.onRemoveCallback = list =>
            {
                if (list.index < 0 || list.index >= settings.customEnumTypeFullNames.Count)
                    return;
                settings.customEnumTypeFullNames.RemoveAt(list.index);
                MarkEnumsDirty(settings);
            };

            _enumReorderableList.onReorderCallback = _ => MarkEnumsDirty(settings);
        }

        private static void MarkEnumsDirty(UniConfigEditorSettings settings)
        {
            EnumTypeUtil.ClearCache();
            settings.SaveSettings();
        }

        private void OnGUI()
        {
            UniConfigEditorSettings settings = UniConfigEditorSettings.instance;
            settings.customEnumTypeFullNames ??= new List<string>();

            // ScriptableSingleton 重载后 list 引用可能变化，需重建
            if (_enumReorderableList == null ||
                !ReferenceEquals(_enumReorderableList.list, settings.customEnumTypeFullNames))
                RebuildEnumList();

            float previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 148f;
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUI.BeginChangeCheck();

            BeginSection(UniConfigLoc.T("settings.code_gen"));
            settings.csharpExportDirectory =
                EditorGUILayout.TextField(UniConfigLoc.T("settings.cs_dir"), settings.csharpExportDirectory);
            settings.rootNamespace =
                EditorGUILayout.TextField(UniConfigLoc.T("settings.root_ns"), settings.rootNamespace);
            EndSection();

            BeginSection(UniConfigLoc.T("settings.export"));
            settings.resourcesExportDirectory = EditorGUILayout.TextField(
                new GUIContent(UniConfigLoc.T("settings.res_dir"), UniConfigLoc.T("settings.export_file_hint")),
                settings.resourcesExportDirectory);
            settings.streamingAssetsExportDirectory = EditorGUILayout.TextField(
                new GUIContent(UniConfigLoc.T("settings.sa_dir"), UniConfigLoc.T("settings.export_file_hint")),
                settings.streamingAssetsExportDirectory);
            settings.serializeMode = EditorGUILayout.Popup(
                new GUIContent(UniConfigLoc.T("settings.serialize_mode"), UniConfigLoc.T("settings.serialize_mode_hint")),
                settings.serializeMode == 1 ? 1 : 0,
                new[]
                {
                    UniConfigLoc.T("settings.serialize_per_row"),
                    UniConfigLoc.T("settings.serialize_array")
                });
            EditorGUILayout.LabelField(UniConfigLoc.T("settings.export_file_short"), EditorStyles.miniLabel);
            EndSection();

            BeginSection(UniConfigLoc.T("settings.editor"));
            settings.editorLanguage = EditorGUILayout.Popup(
                UniConfigLoc.T("language"),
                settings.editorLanguage,
                new[] { "中文", "English" });
            settings.autoSaveOnClose =
                EditorGUILayout.Toggle(UniConfigLoc.T("settings.auto_save_close"), settings.autoSaveOnClose);
            settings.editorHotkeyEnabled =
                EditorGUILayout.Toggle(UniConfigLoc.T("settings.hotkey"), settings.editorHotkeyEnabled);
            if (!settings.editorHotkeyEnabled)
                StopHotkeyCapture();
            using (new EditorGUI.DisabledScope(!settings.editorHotkeyEnabled))
                DrawHotkeyField(settings);
            bool prevAutoRowId = settings.autoRowIdField;
            settings.autoRowIdField = EditorGUILayout.Toggle(
                new GUIContent(UniConfigLoc.T("settings.auto_row_id"), UniConfigLoc.T("settings.auto_row_id_hint")),
                settings.autoRowIdField);
            EndSection();

            DrawLlmAgentSettings(settings);

            BeginSection(new GUIContent(UniConfigLoc.T("settings.color_tags"), UniConfigLoc.T("settings.color_tags_hint")));
            DrawRowColorTags(settings);
            EndSection();

            BeginSection(new GUIContent(UniConfigLoc.T("settings.enums"), UniConfigLoc.T("settings.enums_hint")));
            _enumReorderableList.DoLayoutList();
            EndSection();

            if (EditorGUI.EndChangeCheck())
            {
                NormalizeEnumTypes(settings, removeEmpty: false);
                settings.llmAgentPort = settings.ResolvedLlmAgentPort();
                settings.SaveSettings();
                AgentHost.ApplyFromSettings();
                if (!prevAutoRowId && settings.autoRowIdField)
                    TryApplyAutoRowIds();
                Repaint();
            }

            EditorGUILayout.EndScrollView();
            EditorGUIUtility.labelWidth = previousLabelWidth;

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(UniConfigLoc.T("settings.open_editor"), GUILayout.Height(26), GUILayout.Width(180)))
                    ConfigEditorWindow.Open();
                GUILayout.FlexibleSpace();
            }

            EditorGUILayout.Space(6);
        }

        private static void BeginSection(string title)
        {
            BeginSection(new GUIContent(title));
        }

        private static void BeginSection(GUIContent title)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUILayout.Space(2);
        }

        private static void EndSection()
        {
            EditorGUILayout.EndVertical();
        }

        private void OnDisable()
        {
            StopHotkeyCapture();
            UniConfigEditorSettings settings = UniConfigEditorSettings.instance;
            if (settings == null) return;
            NormalizeEnumTypes(settings, removeEmpty: true);
            EnumTypeUtil.ClearCache();
            settings.SaveSettings();
        }

        private static void DrawLlmAgentSettings(UniConfigEditorSettings settings)
        {
            BeginSection("LLM Agent");
            settings.llmAgentEnabled =
                EditorGUILayout.Toggle(UniConfigLoc.T("settings.llm_agent"), settings.llmAgentEnabled);
            if (!settings.llmAgentEnabled)
            {
                EditorGUILayout.LabelField(UniConfigLoc.T("settings.llm_agent_off"), EditorStyles.miniLabel);
                EndSection();
                return;
            }

            EditorGUILayout.BeginHorizontal();
            settings.llmAgentPort = EditorGUILayout.IntField(
                new GUIContent(UniConfigLoc.T("settings.llm_agent_port"), UniConfigLoc.T("settings.llm_agent_port_hint")),
                settings.llmAgentPort);
            string actual = AgentHost.IsListening
                ? AgentHost.ListeningPort.ToString()
                : UniConfigLoc.T("settings.llm_agent_stopped");
            EditorGUILayout.LabelField(
                UniConfigLoc.T("settings.llm_agent_actual_port") + "  " + actual,
                GUILayout.MinWidth(160f));
            EditorGUILayout.EndHorizontal();
            if (settings.llmAgentPort == 0)
                EditorGUILayout.LabelField(UniConfigLoc.T("settings.llm_agent_port_hint"), EditorStyles.miniLabel);
            if (AgentHost.IsListening && AgentHost.UsedTemporaryPort && settings.llmAgentPort > 0)
                EditorGUILayout.HelpBox(UniConfigLoc.T("settings.llm_agent_temp_port"), MessageType.Warning);
            if (!string.IsNullOrEmpty(AgentHost.LastError))
                EditorGUILayout.HelpBox(AgentHost.LastError, MessageType.Error);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(UniConfigLoc.T("settings.llm_agent_delete"), EditorStyles.miniBoldLabel);
            if (settings.llmAgentDeleteAllowAll)
                EditorGUILayout.HelpBox(UniConfigLoc.T("settings.llm_agent_allow_all"), MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            DrawDeletePolicy(settings, AgentDeleteKind.Module, "settings.llm_agent_delete_module");
            DrawDeletePolicy(settings, AgentDeleteKind.Table, "settings.llm_agent_delete_table");
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            DrawDeletePolicy(settings, AgentDeleteKind.Field, "settings.llm_agent_delete_field");
            DrawDeletePolicy(settings, AgentDeleteKind.Row, "settings.llm_agent_delete_row");
            EditorGUILayout.EndHorizontal();
            EndSection();
        }

        private static void DrawDeletePolicy(UniConfigEditorSettings settings, AgentDeleteKind kind, string labelKey)
        {
            bool ask = settings.ShouldAskAgentDelete(kind);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(UniConfigLoc.T(labelKey), GUILayout.Width(64f));
            int next = EditorGUILayout.Popup(
                ask ? 0 : 1,
                new[] { UniConfigLoc.T("settings.llm_agent_ask"), UniConfigLoc.T("settings.llm_agent_allow") });
            EditorGUILayout.EndHorizontal();
            bool nextAsk = next == 0;
            if (nextAsk == ask)
                return;
            settings.SetAgentDeleteAsk(kind, nextAsk);
        }

        private void DrawHotkeyField(UniConfigEditorSettings settings)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(UniConfigLoc.T("settings.hotkey.combo"));
            string label = _capturingHotkey
                ? UniConfigLoc.T("settings.hotkey.press")
                : UniConfigEditorHotkey.Format(settings);
            if (GUILayout.Button(label))
            {
                _capturingHotkey = true;
                UniConfigEditorHotkey.IsCapturing = true;
                GUI.FocusControl(null);
            }

            EditorGUILayout.EndHorizontal();
            if (!_capturingHotkey)
                return;

            EditorGUILayout.HelpBox(UniConfigLoc.T("settings.hotkey.hint"), MessageType.None);
            Event current = Event.current;
            if (current.type != EventType.KeyDown)
                return;

            if (current.keyCode == KeyCode.Escape)
            {
                StopHotkeyCapture();
                current.Use();
                return;
            }

            if (current.keyCode == KeyCode.None || UniConfigEditorHotkey.IsModifierKey(current.keyCode))
            {
                current.Use();
                Repaint();
                return;
            }

            settings.editorHotkeyKey = current.keyCode;
            settings.editorHotkeyModifiers = UniConfigEditorHotkey.Significant(current.modifiers);
            settings.editorHotkeyReady = true;
            StopHotkeyCapture();
            current.Use();
            GUI.changed = true;
        }

        private void StopHotkeyCapture()
        {
            _capturingHotkey = false;
            UniConfigEditorHotkey.IsCapturing = false;
        }

        /// <summary>
        /// Trim + 非空去重。removeEmpty=false 时保留空槽，保证点 + 能看到新行。
        /// </summary>
        private static void DrawRowColorTags(UniConfigEditorSettings settings)
        {
            settings.rowColorTags ??= new List<RowColorTag>();
            int removeAt = -1;
            for (int i = 0; i < settings.rowColorTags.Count; i++)
            {
                RowColorTag tag = settings.rowColorTags[i] ?? new RowColorTag();
                settings.rowColorTags[i] = tag;
                EditorGUILayout.BeginHorizontal();
                tag.name = EditorGUILayout.TextField(tag.name ?? string.Empty, GUILayout.Width(120));
                tag.color = EditorGUILayout.ColorField(GUIContent.none, tag.color, false, false, false);
                if (GUILayout.Button("-", GUILayout.Width(24)))
                    removeAt = i;
                EditorGUILayout.EndHorizontal();
            }

            if (removeAt >= 0)
                settings.rowColorTags.RemoveAt(removeAt);
            if (GUILayout.Button(UniConfigLoc.T("settings.color_tag_add"), GUILayout.Width(120)))
                settings.rowColorTags.Add(new RowColorTag { name = "新颜色", color = Color.white });
        }

        private static void TryApplyAutoRowIds()
        {
            try
            {
                EditorConfigMgr.ApplyAutoRowIds();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("UniConfig", ex.Message, UniConfigLoc.T("ok"));
            }
        }

        private static void NormalizeEnumTypes(UniConfigEditorSettings settings, bool removeEmpty)
        {
            settings.customEnumTypeFullNames ??= new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < settings.customEnumTypeFullNames.Count;)
            {
                string raw = settings.customEnumTypeFullNames[i] ?? string.Empty;
                string trimmed = raw.Trim();

                if (trimmed.Length == 0)
                {
                    if (removeEmpty)
                    {
                        settings.customEnumTypeFullNames.RemoveAt(i);
                        continue;
                    }

                    if (settings.customEnumTypeFullNames[i] != string.Empty)
                        settings.customEnumTypeFullNames[i] = string.Empty;
                    i++;
                    continue;
                }

                if (!seen.Add(trimmed))
                {
                    settings.customEnumTypeFullNames.RemoveAt(i);
                    continue;
                }

                if (!string.Equals(raw, trimmed, StringComparison.Ordinal))
                    settings.customEnumTypeFullNames[i] = trimmed;
                i++;
            }
        }

        [MenuItem("UniConfig/Settings")]
        public static void Open()
        {
            UniConfigSettingsWindow window = GetWindow<UniConfigSettingsWindow>("UniConfig Settings");
            window.minSize = new Vector2(520, 420);
            window.Show();
        }
    }
}
