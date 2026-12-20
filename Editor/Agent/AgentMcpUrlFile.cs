using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace UniConfig.Editor
{
    /// <summary>
    /// 把 Agent 监听地址写到 Config/config_mcp_url.json，供 LLM 读取。
    /// </summary>
    internal static class AgentMcpUrlFile
    {
        public const string FileName = "config_mcp_url.json";

        public static string FilePath => Path.Combine(ConfigPaths.ConfigRoot, FileName);

        public static void Write(bool enable, int port)
        {
            try
            {
                ConfigPaths.EnsureDirectory(ConfigPaths.ConfigRoot);
                string url = port > 0 ? "http://127.0.0.1:" + port : string.Empty;
                string json = AgentJson.Write(new System.Collections.Generic.Dictionary<string, object>
                {
                    ["url"] = url,
                    ["enable"] = enable && port > 0
                });
                string path = FilePath;
                string tempPath = path + ".tmp";
                File.WriteAllText(tempPath, json, new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(tempPath, path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UniConfig] 写入 config_mcp_url.json 失败: " + ex.Message);
            }
        }

        public static int ReadPort()
        {
            try
            {
                string path = FilePath;
                if (!File.Exists(path))
                    return 0;
                object parsed = AgentJson.Parse(File.ReadAllText(path, Encoding.UTF8));
                if (parsed is not System.Collections.Generic.Dictionary<string, object> obj)
                    return 0;
                string url = AgentJson.GetString(obj, "url");
                return ParsePort(url);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static int ParsePort(string url)
        {
            if (string.IsNullOrEmpty(url))
                return 0;
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
                return 0;
            if (uri.Port < 1 || uri.Port > 65535)
                return 0;
            return uri.Port;
        }
    }
}
