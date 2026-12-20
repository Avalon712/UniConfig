using UnityEditor;
using UnityEngine;

namespace UniConfig.Editor
{
    /// <summary>按设置启停 LLM Agent HTTP 服务。</summary>
    [InitializeOnLoad]
    public static class AgentHost
    {
        private static AgentHttpServer _server;

        public static bool IsListening => _server != null && _server.IsListening;

        public static int ListeningPort => _server != null ? _server.Port : 0;

        public static bool UsedTemporaryPort { get; private set; }

        public static string LastError { get; private set; }

        static AgentHost()
        {
            AssemblyReloadEvents.beforeAssemblyReload += StopForReload;
            AssemblyReloadEvents.afterAssemblyReload += ApplyFromSettings;
            EditorApplication.quitting += StopAndDisableUrl;
            EditorApplication.delayCall += ApplyFromSettings;
        }

        public static void ApplyFromSettings()
        {
            UniConfigEditorSettings settings = UniConfigEditorSettings.instance;
            settings?.EnsureLlmAgentDeleteDefaults();
            settings?.EnsureLlmAgentPortDefault();
            if (settings == null || !settings.llmAgentEnabled)
            {
                StopAndDisableUrl();
                return;
            }

            int preferred = settings.ResolvedLlmAgentPort();
            if (preferred == 0 && IsListening)
            {
                AgentMcpUrlFile.Write(true, ListeningPort);
                return;
            }

            if (IsListening && !UsedTemporaryPort && ListeningPort == preferred)
            {
                AgentMcpUrlFile.Write(true, ListeningPort);
                return;
            }

            if (IsListening && UsedTemporaryPort && preferred > 0 && ListeningPort != preferred &&
                !PreferredPortFree(preferred))
            {
                AgentMcpUrlFile.Write(true, ListeningPort);
                return;
            }

            int resumePort = AgentMcpUrlFile.ReadPort();
            StopServer();
            if (!AgentHttpServer.TryBindPreferred(preferred, resumePort, out int port, out bool temporary,
                    out string error))
            {
                LastError = error;
                AgentMcpUrlFile.Write(false, 0);
                Debug.LogWarning("[UniConfig] LLM Agent 启动失败: " + error);
                return;
            }

            if (StartServer(port, temporary))
                return;

            if (!temporary &&
                AgentHttpServer.TryBindPreferred(preferred, resumePort, out int fallback, out bool fallbackTemporary,
                    out _) &&
                fallbackTemporary &&
                StartServer(fallback, true))
                return;
        }

        public static void Stop()
        {
            StopAndDisableUrl();
        }

        private static void StopForReload()
        {
            int port = ListeningPort > 0 ? ListeningPort : AgentMcpUrlFile.ReadPort();
            StopServer();
            AgentMcpUrlFile.Write(false, port);
        }

        private static void StopAndDisableUrl()
        {
            StopServer();
            AgentMcpUrlFile.Write(false, 0);
        }

        private static bool StartServer(int port, bool temporary)
        {
            try
            {
                _server = new AgentHttpServer();
                _server.Start(port);
                UsedTemporaryPort = temporary;
                LastError = null;
                AgentMcpUrlFile.Write(true, port);
                Debug.Log("[UniConfig] LLM Agent 正在监听 http://127.0.0.1:" + port + "/");
                return true;
            }
            catch (System.Exception ex)
            {
                StopServer();
                LastError = ex.Message;
                AgentMcpUrlFile.Write(false, 0);
                Debug.LogWarning("[UniConfig] LLM Agent 启动失败: " + ex.Message);
                return false;
            }
        }

        private static void StopServer()
        {
            if (_server == null)
            {
                UsedTemporaryPort = false;
                return;
            }

            _server.Stop();
            _server = null;
            UsedTemporaryPort = false;
        }

        private static bool PreferredPortFree(int port)
        {
            try
            {
                System.Net.Sockets.TcpListener probe = new(System.Net.IPAddress.Loopback, port);
                probe.Start();
                probe.Stop();
                return true;
            }
            catch (System.Net.Sockets.SocketException)
            {
                return false;
            }
        }
    }
}
