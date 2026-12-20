using System;
using UnityEditor;
using UnityEngine;

namespace UniConfig.Editor
{
    /// <summary>Agent 删除前的 Unity 确认。超时或取消则拒绝，不执行删除。</summary>
    internal static class AgentDeleteConfirm
    {
        public const double TimeoutSeconds = 30d;

        public static bool TryConfirm(AgentDeleteKind kind, string detail, out string error)
        {
            error = null;
            UniConfigEditorSettings settings = UniConfigEditorSettings.instance;
            if (!settings.ShouldAskAgentDelete(kind))
                return true;

            while (true)
            {
                AgentDeleteConfirmWindow.Result result = AgentDeleteConfirmWindow.Show(kind, detail);
                switch (result)
                {
                    case AgentDeleteConfirmWindow.Result.AllowOnce:
                        return true;
                    case AgentDeleteConfirmWindow.Result.AllowAll:
                        settings.SetAgentDeleteAllowAll(true);
                        return true;
                    case AgentDeleteConfirmWindow.Result.AllowKind:
                        settings.SetAgentDeleteAsk(kind, false);
                        return true;
                    case AgentDeleteConfirmWindow.Result.AskAll:
                        settings.SetAgentDeleteAllowAll(false);
                        continue;
                    case AgentDeleteConfirmWindow.Result.AskKind:
                        settings.SetAgentDeleteAsk(kind, true);
                        continue;
                    case AgentDeleteConfirmWindow.Result.Timeout:
                        error = "删除确认超时，已拒绝";
                        return false;
                    default:
                        error = "用户取消了删除";
                        return false;
                }
            }
        }
    }

    internal sealed class AgentDeleteConfirmWindow : EditorWindow
    {
        public enum Result
        {
            Cancel,
            AllowOnce,
            AllowAll,
            AllowKind,
            AskAll,
            AskKind,
            Timeout
        }

        private AgentDeleteKind _kind;
        private string _detail;
        private double _deadline;
        private Result _result = Result.Cancel;
        private bool _closed;

        public static Result Show(AgentDeleteKind kind, string detail)
        {
            AgentDeleteConfirmWindow window = CreateInstance<AgentDeleteConfirmWindow>();
            window._kind = kind;
            window._detail = detail ?? string.Empty;
            window._deadline = EditorApplication.timeSinceStartup + AgentDeleteConfirm.TimeoutSeconds;
            window.titleContent = new GUIContent(UniConfigLoc.T("agent.delete.title"));
            window.minSize = new Vector2(460f, 360f);
            window.ShowModalUtility();
            Result result = window._result;
            return result;
        }

        private void OnGUI()
        {
            double left = _deadline - EditorApplication.timeSinceStartup;
            if (left <= 0d)
            {
                Finish(Result.Timeout);
                return;
            }

            EditorGUILayout.HelpBox(UniConfigLoc.F("agent.delete.timeout", Mathf.CeilToInt((float)left)), MessageType.Warning);
            EditorGUILayout.LabelField(KindLabel(_kind), EditorStyles.boldLabel);
            EditorGUILayout.TextArea(_detail, GUILayout.ExpandHeight(true));

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(UniConfigLoc.T("agent.delete.confirm")))
                Finish(Result.AllowOnce);
            if (GUILayout.Button(UniConfigLoc.T("agent.delete.cancel")))
                Finish(Result.Cancel);
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button(UniConfigLoc.T("agent.delete.allow_all")))
                Finish(Result.AllowAll);
            if (GUILayout.Button(UniConfigLoc.T("agent.delete.allow_kind")))
                Finish(Result.AllowKind);
            if (GUILayout.Button(UniConfigLoc.T("agent.delete.ask_all")))
                Finish(Result.AskAll);
            if (GUILayout.Button(UniConfigLoc.T("agent.delete.ask_kind")))
                Finish(Result.AskKind);

            Repaint();
        }

        private void Update()
        {
            if (!_closed && EditorApplication.timeSinceStartup >= _deadline)
                Finish(Result.Timeout);
        }

        private void Finish(Result result)
        {
            if (_closed)
                return;
            _closed = true;
            _result = result;
            Close();
        }

        private static string KindLabel(AgentDeleteKind kind)
        {
            switch (kind)
            {
                case AgentDeleteKind.Module:
                    return UniConfigLoc.T("settings.llm_agent_delete_module");
                case AgentDeleteKind.Table:
                    return UniConfigLoc.T("settings.llm_agent_delete_table");
                case AgentDeleteKind.Field:
                    return UniConfigLoc.T("settings.llm_agent_delete_field");
                default:
                    return UniConfigLoc.T("settings.llm_agent_delete_row");
            }
        }
    }
}
