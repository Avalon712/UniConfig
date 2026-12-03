#region

using System;
using System.Collections.Generic;
using UnityEngine;

#endregion

namespace UniConfig.Editor
{
    /// <summary>
    /// 配置编辑器的撤销内容。每一步都登记到 Unity 的 Undo，Ctrl+Z / Ctrl+Y 由 Unity 触发。
    /// 只记录单元格、删列、删行、删表、删模块和重命名。
    /// 加行、加列、拖拽换序、改字段类型会清空栈，避免按旧下标回放。
    /// </summary>
    public sealed class ConfigEditHistory
    {
        public const int Capacity = 100;

        private readonly List<Edit> _undo = new();
        private readonly List<Edit> _redo = new();
        private CellEdit _open;
        private CellEdit _batch;
        private bool _applying;

        public bool Applying => _applying;

        public Action Changed;
        public Action<ConfigTable, int> RefreshRow;
        public Action<ConfigTable, string, string> RemapColumn;
        public Action<ConfigTable, string, bool, bool> ShowColumn;
        public Action<ConfigTable, string> HideColumn;
        public Action<string, string, string, string> Retarget;
        public Action<string, string, bool> Focus;
        public Action<string, string> ClearSelection;

        /// <summary>把这一步登记进 Unity Undo，返回 undo group。</summary>
        public Func<string, int> RecordStep;

        /// <summary>这一步最终没有差异时，从 Unity Undo 里去掉。</summary>
        public Action DiscardStep;

        /// <summary>栈被清空时，同步清掉 Unity 里对应的记录。</summary>
        public Action StepsCleared;

        public void Break()
        {
            if (_applying)
                return;
            _open = null;
            _batch = null;
            _undo.Clear();
            _redo.Clear();
            StepsCleared?.Invoke();
        }

        public void RecordCell(ConfigTable table, int row, string field, string oldValue, string newValue, string control)
        {
            if (_applying || table == null || row < 0 || string.IsNullOrEmpty(field))
                return;
            oldValue ??= string.Empty;
            newValue ??= string.Empty;
            if (string.Equals(oldValue, newValue, StringComparison.Ordinal))
                return;

            if (_batch != null)
            {
                if (_batch.Matches(table, row))
                {
                    _batch.Set(field, oldValue, newValue);
                    return;
                }

                EndCellBatch();
            }

            if (_open != null && _open.Matches(table, row) && SameControl(_open.Control, control))
            {
                _open.Set(field, oldValue, newValue);
                return;
            }

            SealOpen();
            CellEdit edit = new(table, row, control);
            edit.Set(field, oldValue, newValue);
            Push(edit);
            _open = edit;
        }

        public void BeginCellBatch(ConfigTable table, int row)
        {
            if (_applying || table == null || row < 0)
                return;
            EndCellBatch();
            SealOpen();
            _batch = new CellEdit(table, row, null);
        }

        public void EndCellBatch()
        {
            CellEdit batch = _batch;
            _batch = null;
            if (batch != null && batch.HasChanges)
                Push(batch);
        }

        /// <summary>鼠标按下时结束调色板、曲线、枚举、范围拖动这类没有文本焦点的连续编辑。</summary>
        public void NotePointerDown()
        {
            if (_open != null && string.IsNullOrEmpty(_open.Control))
                SealOpen();
        }

        /// <summary>文本格子失去焦点后，后续再编辑同一格算新的一步。</summary>
        public void SealIfUnfocused(string focused)
        {
            if (_open == null || string.IsNullOrEmpty(_open.Control))
                return;
            if (string.IsNullOrEmpty(focused) ||
                string.Equals(focused, _open.Control, StringComparison.Ordinal))
                return;
            SealOpen();
        }

        public void RecordRowDeleted(ConfigTable table, int index, ConfigItem item, string label)
        {
            if (_applying || table == null || item == null || index < 0)
                return;
            SealOpen();
            EndCellBatch();
            Push(new RowDeleteEdit(table, index, item, label));
        }

        public void RecordColumnsDeleted(ConfigTable table, List<ColumnSnapshot> columns, string label)
        {
            if (_applying || table == null || columns == null || columns.Count == 0)
                return;
            SealOpen();
            EndCellBatch();
            Push(new ColumnDeleteEdit(table, columns, label));
        }

        public void RecordTableDeleted(string moduleName, ConfigTable table, int index, string label)
        {
            if (_applying || table == null || string.IsNullOrEmpty(moduleName))
                return;
            SealOpen();
            EndCellBatch();
            Push(new TableDeleteEdit(moduleName, table, index, label));
        }

        public void RecordModuleDeleted(ConfigModule module, string label)
        {
            if (_applying || module == null || string.IsNullOrEmpty(module.moduleName))
                return;
            SealOpen();
            EndCellBatch();
            Push(new ModuleDeleteEdit(module, label));
        }

        public void RecordModuleRenamed(string oldName, string newName, string label)
        {
            if (_applying || string.IsNullOrEmpty(oldName) || string.IsNullOrEmpty(newName) ||
                string.Equals(oldName, newName, StringComparison.Ordinal))
                return;
            SealOpen();
            EndCellBatch();
            Push(new ModuleRenameEdit(oldName, newName, label));
        }

        public void RecordTableRenamed(string moduleName, string oldName, string newName, string label)
        {
            if (_applying || string.IsNullOrEmpty(moduleName) || string.IsNullOrEmpty(oldName) ||
                string.IsNullOrEmpty(newName) || string.Equals(oldName, newName, StringComparison.Ordinal))
                return;
            SealOpen();
            EndCellBatch();
            Push(new TableRenameEdit(moduleName, oldName, newName, label));
        }

        public void RecordFieldRenamed(ConfigTable table, string oldName, string newName, string label)
        {
            if (_applying || table == null || string.IsNullOrEmpty(oldName) || string.IsNullOrEmpty(newName) ||
                string.Equals(oldName, newName, StringComparison.Ordinal))
                return;
            SealOpen();
            EndCellBatch();
            Push(new FieldRenameEdit(table, oldName, newName, label));
        }

        public bool TryUndoGroup(int group, out string label)
        {
            label = null;
            if (_applying)
                return false;

            if (_open != null && _open.Group == group)
            {
                CellEdit edit = _open;
                _open = null;
                if (!edit.HasChanges)
                {
                    _undo.Remove(edit);
                    return false;
                }
            }
            else
            {
                SealOpen();
            }

            EndCellBatch();
            if (_undo.Count == 0 || _undo[_undo.Count - 1].Group != group)
                return false;

            Edit top = _undo[_undo.Count - 1];
            _applying = true;
            try
            {
                top.Undo(this);
            }
            finally
            {
                _applying = false;
            }

            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add(top);
            Changed?.Invoke();
            label = top.Label;
            return true;
        }

        public bool TryRedoGroup(int group, out string label)
        {
            label = null;
            if (_applying)
                return false;

            SealOpen();
            EndCellBatch();
            if (_redo.Count == 0 || _redo[_redo.Count - 1].Group != group)
                return false;

            Edit top = _redo[_redo.Count - 1];
            _applying = true;
            try
            {
                top.Redo(this);
            }
            finally
            {
                _applying = false;
            }

            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add(top);
            Changed?.Invoke();
            label = top.Label;
            return true;
        }

        private void SealOpen()
        {
            if (_open == null)
                return;
            CellEdit edit = _open;
            _open = null;
            if (!edit.HasChanges)
            {
                _undo.Remove(edit);
                DiscardStep?.Invoke();
            }
        }

        private void Push(Edit edit)
        {
            if (edit == null || _applying)
                return;
            _redo.Clear();
            if (RecordStep != null)
                edit.Group = RecordStep(edit.Label);
            _undo.Add(edit);
            while (_undo.Count > Capacity)
            {
                if (ReferenceEquals(_undo[0], _open))
                    _open = null;
                _undo.RemoveAt(0);
            }
        }

        private static bool SameControl(string open, string control)
        {
            if (string.IsNullOrEmpty(open) && string.IsNullOrEmpty(control))
                return true;
            return string.Equals(open, control, StringComparison.Ordinal);
        }

        private static void MoveFieldValues(ConfigTable table, string from, string to)
        {
            if (table?.items == null)
                return;
            for (int i = 0; i < table.items.Count; i++)
            {
                ConfigItem item = table.items[i];
                if (item?.fieldData == null)
                    continue;
                string value = item.GetValue(from);
                item.fieldData.Remove(from);
                item.SetValue(to, value);
            }

            ConstraintEvaluator.RetargetFieldName(table, from, to);
        }

        private static void RemoveColumn(ConfigTable table, string fieldName)
        {
            if (table?.fields == null || string.IsNullOrEmpty(fieldName))
                return;
            int index = table.GetFieldIndex(fieldName);
            if (index < 0)
                return;
            table.fields.RemoveAt(index);
            if (table.items != null)
            {
                for (int i = 0; i < table.items.Count; i++)
                    table.items[i]?.fieldData?.Remove(fieldName);
            }

            ConstraintEvaluator.RemoveConstraintsOnField(table, fieldName);
            UniConfigEditorSettings.instance.RemoveColumnWidth(table.moduleName, table.tableName, fieldName);
        }

        public sealed class ColumnSnapshot
        {
            public int Index;
            public ConfigField Field;
            public string[] Values;
            public List<FieldConstraint> Constraints;
            public List<int> ConstraintIndexes;
            public float Width;
            public bool InSearch;
            public bool Visible;
        }

        private abstract class Edit
        {
            public string Label;
            public int Group = -1;

            public abstract void Undo(ConfigEditHistory history);

            public abstract void Redo(ConfigEditHistory history);
        }

        private sealed class CellEdit : Edit
        {
            private readonly List<Change> _changes = new();

            public CellEdit(ConfigTable table, int row, string control)
            {
                Table = table;
                Row = row;
                Control = control;
                Label = UniConfigLoc.T("edit.cell");
            }

            public ConfigTable Table { get; }
            public int Row { get; }
            public string Control { get; }

            public bool HasChanges
            {
                get
                {
                    for (int i = 0; i < _changes.Count; i++)
                    {
                        if (!string.Equals(_changes[i].Old, _changes[i].New, StringComparison.Ordinal))
                            return true;
                    }

                    return false;
                }
            }

            public bool Matches(ConfigTable table, int row)
            {
                return ReferenceEquals(Table, table) && Row == row;
            }

            public void Set(string field, string oldValue, string newValue)
            {
                for (int i = 0; i < _changes.Count; i++)
                {
                    if (!string.Equals(_changes[i].Field, field, StringComparison.Ordinal))
                        continue;
                    Change updated = _changes[i];
                    updated.New = newValue ?? string.Empty;
                    _changes[i] = updated;
                    return;
                }

                _changes.Add(new Change
                {
                    Field = field,
                    Old = oldValue ?? string.Empty,
                    New = newValue ?? string.Empty
                });
            }

            public override void Undo(ConfigEditHistory history)
            {
                Apply(history, true);
            }

            public override void Redo(ConfigEditHistory history)
            {
                Apply(history, false);
            }

            private void Apply(ConfigEditHistory history, bool undo)
            {
                if (Table?.items == null || Row < 0 || Row >= Table.items.Count)
                    return;
                ConfigItem item = Table.items[Row];
                if (item == null)
                    return;
                for (int i = 0; i < _changes.Count; i++)
                {
                    Change change = _changes[i];
                    item.SetValue(change.Field, undo ? change.Old : change.New);
                }

                history.Focus?.Invoke(Table.moduleName, Table.tableName, true);
                history.RefreshRow?.Invoke(Table, Row);
            }

            private struct Change
            {
                public string Field;
                public string Old;
                public string New;
            }
        }

        private sealed class RowDeleteEdit : Edit
        {
            private readonly ConfigTable _table;
            private readonly int _index;
            private readonly ConfigItem _item;

            public RowDeleteEdit(ConfigTable table, int index, ConfigItem item, string label)
            {
                _table = table;
                _index = index;
                _item = item;
                Label = label;
            }

            public override void Undo(ConfigEditHistory history)
            {
                _table.items ??= new List<ConfigItem>();
                int index = _index < 0 ? 0 : _index;
                if (index > _table.items.Count)
                    index = _table.items.Count;
                _table.items.Insert(index, _item);
                _table.cachedRowCount = _table.items.Count;
                EditorConfigMgr.EnsureAutoRowId(_table);
                history.Focus?.Invoke(_table.moduleName, _table.tableName, true);
                history.RefreshRow?.Invoke(_table, -1);
                history.RefreshRow?.Invoke(_table, index);
            }

            public override void Redo(ConfigEditHistory history)
            {
                if (_table.items == null)
                    return;
                int index = _table.items.IndexOf(_item);
                if (index < 0)
                    return;
                _table.items.RemoveAt(index);
                _table.cachedRowCount = _table.items.Count;
                EditorConfigMgr.EnsureAutoRowId(_table);
                history.Focus?.Invoke(_table.moduleName, _table.tableName, true);
                history.RefreshRow?.Invoke(_table, -1);
            }
        }

        private sealed class ColumnDeleteEdit : Edit
        {
            private readonly ConfigTable _table;
            private readonly List<ColumnSnapshot> _columns;

            public ColumnDeleteEdit(ConfigTable table, List<ColumnSnapshot> columns, string label)
            {
                _table = table;
                _columns = columns;
                Label = label;
            }

            public override void Undo(ConfigEditHistory history)
            {
                _table.fields ??= new List<ConfigField>();
                var constraints = new List<KeyValuePair<int, FieldConstraint>>();
                for (int i = 0; i < _columns.Count; i++)
                {
                    ColumnSnapshot column = _columns[i];
                    if (column?.Field == null)
                        continue;
                    int index = column.Index;
                    if (index < 0 || index > _table.fields.Count)
                        index = _table.fields.Count;
                    _table.fields.Insert(index, column.Field);
                    if (_table.items != null && column.Values != null)
                    {
                        int count = column.Values.Length < _table.items.Count
                            ? column.Values.Length
                            : _table.items.Count;
                        for (int row = 0; row < count; row++)
                            _table.items[row]?.SetValue(column.Field.name, column.Values[row]);
                    }

                    if (column.Width > 0.5f)
                    {
                        UniConfigEditorSettings.instance.SetColumnWidth(
                            _table.moduleName, _table.tableName, column.Field.name, column.Width, 0f);
                    }

                    if (column.Constraints != null)
                    {
                        for (int c = 0; c < column.Constraints.Count; c++)
                        {
                            int at = column.ConstraintIndexes != null && c < column.ConstraintIndexes.Count
                                ? column.ConstraintIndexes[c]
                                : int.MaxValue;
                            constraints.Add(new KeyValuePair<int, FieldConstraint>(at, column.Constraints[c]));
                        }
                    }

                    history.ShowColumn?.Invoke(_table, column.Field.name, column.InSearch, column.Visible);
                }

                constraints.Sort((a, b) => a.Key.CompareTo(b.Key));
                _table.constraints ??= new List<FieldConstraint>();
                for (int i = 0; i < constraints.Count; i++)
                {
                    FieldConstraint constraint = constraints[i].Value;
                    if (constraint == null || _table.constraints.Contains(constraint))
                        continue;
                    int index = constraints[i].Key;
                    if (index < 0 || index > _table.constraints.Count)
                        index = _table.constraints.Count;
                    _table.constraints.Insert(index, constraint);
                }

                history.Focus?.Invoke(_table.moduleName, _table.tableName, true);
                history.RefreshRow?.Invoke(_table, -1);
            }

            public override void Redo(ConfigEditHistory history)
            {
                for (int i = _columns.Count - 1; i >= 0; i--)
                {
                    ColumnSnapshot column = _columns[i];
                    if (column?.Field == null)
                        continue;
                    RemoveColumn(_table, column.Field.name);
                    history.HideColumn?.Invoke(_table, column.Field.name);
                }

                history.Focus?.Invoke(_table.moduleName, _table.tableName, true);
                history.RefreshRow?.Invoke(_table, -1);
            }
        }

        private sealed class TableDeleteEdit : Edit
        {
            private readonly string _moduleName;
            private readonly ConfigTable _table;
            private readonly int _index;

            public TableDeleteEdit(string moduleName, ConfigTable table, int index, string label)
            {
                _moduleName = moduleName;
                _table = table;
                _index = index;
                Label = label;
            }

            public override void Undo(ConfigEditHistory history)
            {
                EditorConfigMgr.RestoreDeletedTable(_moduleName, _table, _index);
                history.Focus?.Invoke(_moduleName, _table.tableName, true);
            }

            public override void Redo(ConfigEditHistory history)
            {
                EditorConfigMgr.DeleteTable(_moduleName, _table.tableName);
                history.ClearSelection?.Invoke(_moduleName, _table.tableName);
            }
        }

        private sealed class ModuleDeleteEdit : Edit
        {
            private readonly ConfigModule _module;

            public ModuleDeleteEdit(ConfigModule module, string label)
            {
                _module = module;
                Label = label;
            }

            public override void Undo(ConfigEditHistory history)
            {
                EditorConfigMgr.RestoreDeletedModule(_module);
                string tableName = null;
                if (_module.tables != null && _module.tables.Count > 0)
                    tableName = _module.tables[0].tableName;
                history.Focus?.Invoke(_module.moduleName, tableName, true);
            }

            public override void Redo(ConfigEditHistory history)
            {
                EditorConfigMgr.DeleteModule(_module.moduleName);
                history.ClearSelection?.Invoke(_module.moduleName, null);
            }
        }

        private sealed class ModuleRenameEdit : Edit
        {
            private readonly string _oldName;
            private readonly string _newName;

            public ModuleRenameEdit(string oldName, string newName, string label)
            {
                _oldName = oldName;
                _newName = newName;
                Label = label;
            }

            public override void Undo(ConfigEditHistory history)
            {
                EditorConfigMgr.RenameModule(_newName, _oldName);
                history.Retarget?.Invoke(_newName, _oldName, null, null);
            }

            public override void Redo(ConfigEditHistory history)
            {
                EditorConfigMgr.RenameModule(_oldName, _newName);
                history.Retarget?.Invoke(_oldName, _newName, null, null);
            }
        }

        private sealed class TableRenameEdit : Edit
        {
            private readonly string _moduleName;
            private readonly string _oldName;
            private readonly string _newName;

            public TableRenameEdit(string moduleName, string oldName, string newName, string label)
            {
                _moduleName = moduleName;
                _oldName = oldName;
                _newName = newName;
                Label = label;
            }

            public override void Undo(ConfigEditHistory history)
            {
                EditorConfigMgr.RenameTable(_moduleName, _newName, _oldName);
                history.Retarget?.Invoke(_moduleName, _moduleName, _newName, _oldName);
            }

            public override void Redo(ConfigEditHistory history)
            {
                EditorConfigMgr.RenameTable(_moduleName, _oldName, _newName);
                history.Retarget?.Invoke(_moduleName, _moduleName, _oldName, _newName);
            }
        }

        private sealed class FieldRenameEdit : Edit
        {
            private readonly ConfigTable _table;
            private readonly string _oldName;
            private readonly string _newName;

            public FieldRenameEdit(ConfigTable table, string oldName, string newName, string label)
            {
                _table = table;
                _oldName = oldName;
                _newName = newName;
                Label = label;
            }

            public override void Undo(ConfigEditHistory history)
            {
                Apply(history, _newName, _oldName);
            }

            public override void Redo(ConfigEditHistory history)
            {
                Apply(history, _oldName, _newName);
            }

            private void Apply(ConfigEditHistory history, string from, string to)
            {
                ConfigField field = null;
                if (_table.fields != null)
                {
                    for (int i = 0; i < _table.fields.Count; i++)
                    {
                        if (string.Equals(_table.fields[i].name, from, StringComparison.Ordinal))
                        {
                            field = _table.fields[i];
                            break;
                        }
                    }
                }

                if (field == null)
                    throw new InvalidOperationException("字段不存在: " + from);

                MoveFieldValues(_table, from, to);
                field.name = to;
                history.RemapColumn?.Invoke(_table, from, to);
                history.Focus?.Invoke(_table.moduleName, _table.tableName, true);
                history.RefreshRow?.Invoke(_table, -1);
            }
        }
    }

    /// <summary>
    /// 仅用来在 Unity Undo 栈上占一个位置。单元格数据本身不序列化在这里。
    /// </summary>
    public sealed class ConfigUndoAnchor : ScriptableObject
    {
        [SerializeField] private int generation;

        public void Bump()
        {
            generation++;
        }
    }
}
