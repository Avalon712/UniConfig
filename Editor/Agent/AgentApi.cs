using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using UnityEngine;

namespace UniConfig.Editor
{
    /// <summary>把本机 HTTP 请求转到 <see cref="EditorConfigMgr"/>。</summary>
    internal static class AgentApi
    {
        public static void Handle(HttpListenerContext context)
        {
            HttpListenerRequest request = context.Request;
            if (request.RemoteEndPoint != null && !IPAddress.IsLoopback(request.RemoteEndPoint.Address))
            {
                WriteError(context, 403, "只接受本机请求");
                return;
            }

            string method = request.HttpMethod ?? string.Empty;
            string path = request.Url != null ? request.Url.AbsolutePath.TrimEnd('/') : string.Empty;
            if (path.Length == 0)
                path = "/";

            try
            {
                Dispatch(context, method, path);
            }
            catch (AgentHttpException ex)
            {
                WriteError(context, ex.Status, ex.Message);
            }
            catch (ArgumentException ex)
            {
                WriteError(context, 400, ex.Message);
            }
            catch (FormatException ex)
            {
                WriteError(context, 400, ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                WriteError(context, Classify(ex.Message), ex.Message);
            }
        }

        public static void WriteError(HttpListenerContext context, int status, string error)
        {
            Write(context, status, new Dictionary<string, object>
            {
                ["ok"] = false,
                ["error"] = error ?? string.Empty
            });
        }

        private static void Dispatch(HttpListenerContext context, string method, string path)
        {
            if (method == "GET" && path == "/health")
            {
                WriteOk(context, new Dictionary<string, object>
                {
                    ["listening"] = AgentHost.IsListening,
                    ["port"] = AgentHost.ListeningPort,
                    ["preferredPort"] = UniConfigEditorSettings.instance.ResolvedLlmAgentPort(),
                    ["temporaryPort"] = AgentHost.UsedTemporaryPort
                });
                return;
            }

            if (method == "GET" && path == "/modules")
            {
                WriteOk(context, ListModules());
                return;
            }

            if (method == "POST" && path == "/modules")
            {
                Dictionary<string, object> body = ReadObject(context);
                string name = Require(body, "name");
                string exporter = AgentJson.GetString(body, "exporter");
                ConfigModule module = EditorConfigMgr.CreateModule(name, exporter);
                Notify();
                WriteOk(context, ModuleData(module));
                return;
            }

            if (method == "DELETE" && path.StartsWith("/modules/", StringComparison.Ordinal))
            {
                string moduleName = Decode(path.Substring("/modules/".Length));
                if (moduleName.IndexOf('/') >= 0)
                    throw new AgentHttpException(404, "未知路径");
                DeleteModule(context, moduleName);
                return;
            }

            if (method == "POST" && path.StartsWith("/modules/", StringComparison.Ordinal) &&
                path.EndsWith("/tables", StringComparison.Ordinal))
            {
                string moduleName = Decode(path.Substring("/modules/".Length, path.Length - "/modules/".Length - "/tables".Length));
                CreateTable(context, moduleName);
                return;
            }

            if (path.StartsWith("/tables/", StringComparison.Ordinal))
            {
                HandleTable(context, method, path.Substring("/tables/".Length));
                return;
            }

            if (method == "POST" && path == "/generate-csharp")
            {
                string generated = EditorConfigMgr.GenerateCsharp();
                Notify();
                WriteOk(context, new Dictionary<string, object>
                {
                    ["path"] = generated ?? string.Empty,
                    ["waitingForCompile"] = EditorConfigMgr.ExportWaitsForCompile
                });
                return;
            }

            if (method == "POST" && path == "/export")
            {
                EditorConfigMgr.ExportConfigs();
                WriteOk(context, new Dictionary<string, object>
                {
                    ["exported"] = !EditorConfigMgr.ExportWaitsForCompile,
                    ["waitingForCompile"] = EditorConfigMgr.ExportWaitsForCompile
                });
                return;
            }

            throw new AgentHttpException(404, "未知路径");
        }

        private static void HandleTable(HttpListenerContext context, string method, string rest)
        {
            string[] parts = rest.Split('/');
            if (parts.Length == 0 || string.IsNullOrEmpty(parts[0]))
                throw new AgentHttpException(404, "未知路径");

            string tableName = Decode(parts[0]);
            if (parts.Length == 1 && method == "GET")
            {
                WriteOk(context, TableData(EditorConfigMgr.RequireTable(tableName)));
                return;
            }

            if (parts.Length == 1 && method == "DELETE")
            {
                DeleteTable(context, tableName);
                return;
            }

            if (parts.Length >= 2 && parts[1] == "fields")
            {
                HandleFields(context, method, tableName, parts);
                return;
            }

            if (parts.Length >= 2 && parts[1] == "rows")
            {
                HandleRows(context, method, tableName, parts);
                return;
            }

            throw new AgentHttpException(404, "未知路径");
        }

        private static void HandleFields(HttpListenerContext context, string method, string tableName, string[] parts)
        {
            if (parts.Length == 2 && method == "POST")
            {
                Dictionary<string, object> body = ReadObject(context);
                ConfigField field = EditorConfigMgr.AddField(
                    tableName,
                    Require(body, "name"),
                    Require(body, "type"),
                    AgentJson.GetString(body, "enumTypeFullName"),
                    AgentJson.GetString(body, "remark"));
                Notify();
                WriteOk(context, FieldData(field));
                return;
            }

            if (parts.Length == 3 && method == "PATCH")
            {
                Dictionary<string, object> body = ReadObject(context);
                ConfigField field = EditorConfigMgr.UpdateField(
                    tableName,
                    Decode(parts[2]),
                    AgentJson.GetString(body, "name"),
                    AgentJson.GetString(body, "type"),
                    AgentJson.GetString(body, "enumTypeFullName"),
                    AgentJson.GetString(body, "remark"),
                    AgentJson.Has(body, "remark"));
                Notify();
                WriteOk(context, FieldData(field));
                return;
            }

            if (parts.Length == 3 && method == "DELETE")
            {
                string fieldName = Decode(parts[2]);
                ConfigTable table = EditorConfigMgr.RequireTable(tableName);
                if (!table.TryGetField(fieldName, out ConfigField field))
                    throw new AgentHttpException(404, "字段不存在: " + fieldName);
                if (!Confirm(AgentDeleteKind.Field, DescribeField(table, field)))
                {
                    Rejected(context);
                    return;
                }
                EditorConfigMgr.DeleteField(tableName, fieldName);
                Notify();
                WriteOk(context, new Dictionary<string, object> { ["deleted"] = fieldName });
                return;
            }

            throw new AgentHttpException(404, "未知路径");
        }

        private static void HandleRows(HttpListenerContext context, string method, string tableName, string[] parts)
        {
            if (parts.Length == 2 && method == "GET")
            {
                ConfigTable table = EditorConfigMgr.RequireTable(tableName);
                int offset = QueryInt(context, "offset", 0);
                int limit = QueryInt(context, "limit", 100);
                if (offset < 0) offset = 0;
                if (limit < 1) limit = 1;
                if (limit > 500) limit = 500;
                WriteOk(context, RowPage(table, offset, limit));
                return;
            }

            if (parts.Length == 2 && method == "POST")
            {
                Dictionary<string, object> body = ReadObject(context);
                int row = EditorConfigMgr.AddRow(tableName, AgentJson.GetStringMap(body, "values"));
                Notify();
                WriteOk(context, new Dictionary<string, object> { ["row"] = row });
                return;
            }

            if (parts.Length == 3 && method == "PATCH")
            {
                int row = ParseRow(parts[2]);
                Dictionary<string, object> body = ReadObject(context);
                EditorConfigMgr.UpdateRow(tableName, row, AgentJson.GetStringMap(body, "values"));
                Notify();
                WriteOk(context, new Dictionary<string, object> { ["row"] = row });
                return;
            }

            if (parts.Length == 3 && method == "DELETE")
            {
                int row = ParseRow(parts[2]);
                ConfigTable table = EditorConfigMgr.RequireTable(tableName);
                if (table.items == null || row > table.items.Count)
                    throw new AgentHttpException(404, "没有第 " + row + " 行");
                if (!Confirm(AgentDeleteKind.Row, DescribeRow(table, row)))
                {
                    Rejected(context);
                    return;
                }
                EditorConfigMgr.DeleteRow(tableName, row);
                Notify();
                WriteOk(context, new Dictionary<string, object> { ["deleted"] = row });
                return;
            }

            throw new AgentHttpException(404, "未知路径");
        }

        private static void DeleteModule(HttpListenerContext context, string moduleName)
        {
            ConfigModule module = EditorConfigMgr.GetModule(moduleName);
            if (module == null)
                throw new AgentHttpException(404, "模块不存在: " + moduleName);
            if (!Confirm(AgentDeleteKind.Module, DescribeModule(module)))
            {
                Rejected(context);
                return;
            }

            EditorConfigMgr.DeleteModule(moduleName);
            Notify();
            WriteOk(context, new Dictionary<string, object> { ["deleted"] = moduleName });
        }

        private static void CreateTable(HttpListenerContext context, string moduleName)
        {
            if (EditorConfigMgr.GetModule(moduleName) == null)
                throw new AgentHttpException(404, "模块不存在: " + moduleName);
            Dictionary<string, object> body = ReadObject(context);
            ConfigTable table = EditorConfigMgr.CreateTable(
                moduleName, Require(body, "name"), AgentJson.GetBool(body, "misc", false));
            Notify();
            WriteOk(context, TableData(table));
        }

        private static void DeleteTable(HttpListenerContext context, string tableName)
        {
            ConfigTable table = EditorConfigMgr.RequireTable(tableName);
            if (!Confirm(AgentDeleteKind.Table, DescribeTable(table)))
            {
                Rejected(context);
                return;
            }

            EditorConfigMgr.DeleteTable(table.moduleName, table.tableName);
            Notify();
            WriteOk(context, new Dictionary<string, object> { ["deleted"] = tableName });
        }

        private static bool Confirm(AgentDeleteKind kind, string detail)
        {
            _lastReject = null;
            if (AgentDeleteConfirm.TryConfirm(kind, detail, out string error))
                return true;
            _lastReject = error;
            return false;
        }

        private static string _lastReject;

        private static void Rejected(HttpListenerContext context)
        {
            WriteError(context, 403, _lastReject ?? "删除被拒绝");
        }

        private static void Notify()
        {
            EditorConfigMgr.NotifyEditorDataChanged();
        }

        private static List<object> ListModules()
        {
            List<object> modules = new();
            foreach (ConfigModule module in EditorConfigMgr.Modules.Values)
            {
                if (module != null)
                    modules.Add(ModuleData(module));
            }

            return modules;
        }

        private static Dictionary<string, object> ModuleData(ConfigModule module)
        {
            List<object> tables = new();
            if (module.tables != null)
            {
                foreach (ConfigTable table in module.tables)
                {
                    if (table == null) continue;
                    tables.Add(new Dictionary<string, object>
                    {
                        ["name"] = table.tableName,
                        ["misc"] = table.misc,
                        ["rowCount"] = table.DisplayRowCount
                    });
                }
            }

            return new Dictionary<string, object>
            {
                ["name"] = module.moduleName,
                ["exporter"] = module.exporterTypeFullName ?? string.Empty,
                ["tables"] = tables
            };
        }

        private static Dictionary<string, object> TableData(ConfigTable table)
        {
            List<object> fields = new();
            if (table.fields != null)
            {
                foreach (ConfigField field in table.fields)
                {
                    if (field != null)
                        fields.Add(FieldData(field));
                }
            }

            return new Dictionary<string, object>
            {
                ["module"] = table.moduleName,
                ["name"] = table.tableName,
                ["misc"] = table.misc,
                ["tableId"] = table.tableId,
                ["rowCount"] = table.items?.Count ?? 0,
                ["fields"] = fields
            };
        }

        private static Dictionary<string, object> FieldData(ConfigField field)
        {
            return new Dictionary<string, object>
            {
                ["name"] = field.name,
                ["type"] = FieldUtils.GetDisplayName(field),
                ["enumTypeFullName"] = field.enumTypeFullName ?? string.Empty,
                ["remark"] = field.remark ?? string.Empty
            };
        }

        private static Dictionary<string, object> RowPage(ConfigTable table, int offset, int limit)
        {
            List<object> rows = new();
            int total = table.items?.Count ?? 0;
            int end = Math.Min(total, offset + limit);
            for (int i = offset; i < end; i++)
                rows.Add(RowData(table, i));
            return new Dictionary<string, object>
            {
                ["total"] = total,
                ["offset"] = offset,
                ["rows"] = rows
            };
        }

        private static Dictionary<string, object> RowData(ConfigTable table, int index)
        {
            Dictionary<string, object> values = new();
            ConfigItem item = table.items[index];
            if (table.fields != null)
            {
                foreach (ConfigField field in table.fields)
                {
                    if (field == null || string.IsNullOrEmpty(field.name))
                        continue;
                    values[field.name] = item != null ? item.GetValue(field.name) : string.Empty;
                }
            }

            return new Dictionary<string, object>
            {
                ["row"] = index + 1,
                ["values"] = values
            };
        }

        private static string DescribeModule(ConfigModule module)
        {
            StringBuilder sb = new();
            sb.Append("模块: ").Append(module.moduleName).Append('\n');
            if (module.tables == null || module.tables.Count == 0)
            {
                sb.Append("没有表");
                return sb.ToString();
            }

            foreach (ConfigTable table in module.tables)
            {
                if (table == null) continue;
                sb.Append(table.tableName).Append("  行数 ").Append(table.DisplayRowCount).Append('\n');
            }

            return sb.ToString();
        }

        private static string DescribeTable(ConfigTable table)
        {
            StringBuilder sb = new();
            sb.Append("模块: ").Append(table.moduleName).Append('\n');
            sb.Append("表: ").Append(table.tableName).Append('\n');
            sb.Append("行数: ").Append(table.items?.Count ?? 0).Append('\n');
            sb.Append("字段:\n");
            if (table.fields != null)
            {
                foreach (ConfigField field in table.fields)
                {
                    if (field == null) continue;
                    sb.Append(field.name).Append("  ").Append(FieldUtils.GetDisplayName(field)).Append('\n');
                }
            }

            return sb.ToString();
        }

        private static string DescribeField(ConfigTable table, ConfigField field)
        {
            int filled = 0;
            if (table.items != null)
            {
                foreach (ConfigItem item in table.items)
                {
                    if (item != null && !string.IsNullOrWhiteSpace(item.GetValue(field.name)))
                        filled++;
                }
            }

            return "表: " + table.tableName + "\n字段: " + field.name + "\n类型: " +
                   FieldUtils.GetDisplayName(field) + "\n非空单元格: " + filled;
        }

        private static string DescribeRow(ConfigTable table, int rowNumber)
        {
            StringBuilder sb = new();
            sb.Append("表: ").Append(table.tableName).Append('\n');
            sb.Append("行号: ").Append(rowNumber).Append('\n');
            ConfigItem item = table.items[rowNumber - 1];
            if (table.fields == null)
                return sb.ToString();
            foreach (ConfigField field in table.fields)
            {
                if (field == null) continue;
                sb.Append(field.name).Append(": ")
                    .Append(item != null ? item.GetValue(field.name) : string.Empty)
                    .Append('\n');
            }

            return sb.ToString();
        }

        private static Dictionary<string, object> ReadObject(HttpListenerContext context)
        {
            return AgentJson.ParseObject(AgentHttpServer.ReadBody(context.Request));
        }

        private static string Require(Dictionary<string, object> body, string key)
        {
            string value = AgentJson.GetString(body, key);
            if (string.IsNullOrWhiteSpace(value))
                throw new AgentHttpException(400, "缺少 " + key);
            return value.Trim();
        }

        private static int QueryInt(HttpListenerContext context, string key, int fallback)
        {
            string raw = context.Request.QueryString[key];
            if (string.IsNullOrEmpty(raw))
                return fallback;
            if (!int.TryParse(raw, out int value))
                throw new AgentHttpException(400, key + " 必须是整数");
            return value;
        }

        private static int ParseRow(string text)
        {
            if (!int.TryParse(Decode(text), out int row) || row <= 0)
                throw new AgentHttpException(400, "行号从 1 开始");
            return row;
        }

        private static string Decode(string text)
        {
            return Uri.UnescapeDataString(text ?? string.Empty);
        }

        private static int Classify(string message)
        {
            if (string.IsNullOrEmpty(message))
                return 400;
            if (message.IndexOf("不存在", StringComparison.Ordinal) >= 0)
                return 404;
            if (message.IndexOf("已存在", StringComparison.Ordinal) >= 0 ||
                message.IndexOf("全局唯一", StringComparison.Ordinal) >= 0)
                return 409;
            return 400;
        }

        private static void WriteOk(HttpListenerContext context, object data)
        {
            Write(context, 200, new Dictionary<string, object>
            {
                ["ok"] = true,
                ["data"] = data
            });
        }

        private static void Write(HttpListenerContext context, int status, object body)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(AgentJson.Write(body));
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.ContentEncoding = Encoding.UTF8;
            context.Response.ContentLength64 = bytes.Length;
            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
            context.Response.OutputStream.Close();
        }

        private sealed class AgentHttpException : Exception
        {
            public int Status { get; }

            public AgentHttpException(int status, string message) : base(message)
            {
                Status = status;
            }
        }
    }
}
