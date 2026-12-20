using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace UniConfig.Editor
{
    /// <summary>只监听 127.0.0.1 的 Agent HTTP 服务。请求回到主线程后再处理。</summary>
    internal sealed class AgentHttpServer
    {
        private readonly object _gate = new();
        private readonly Queue<PendingRequest> _queue = new();
        private HttpListener _listener;
        private Thread _thread;
        private volatile bool _running;
        private bool _handling;

        public int Port { get; private set; }

        public bool IsListening => _running && _listener != null && _listener.IsListening;

        public void Start(int port)
        {
            Stop();
            HttpListener listener = new();
            listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
            listener.Start();
            _listener = listener;
            Port = port;
            _running = true;
            _thread = new Thread(ListenLoop)
            {
                IsBackground = true,
                Name = "UniConfig.AgentHttp"
            };
            _thread.Start();
            EditorApplication.update -= Pump;
            EditorApplication.update += Pump;
        }

        public void Stop()
        {
            _running = false;
            EditorApplication.update -= Pump;
            HttpListener listener = _listener;
            _listener = null;
            if (listener != null)
            {
                try
                {
                    listener.Stop();
                    listener.Close();
                }
                catch (Exception)
                {
                    // 停止时监听可能已经关掉。
                }
            }

            lock (_gate)
            {
                while (_queue.Count > 0)
                {
                    PendingRequest pending = _queue.Dequeue();
                    pending.Done.Set();
                }
            }
        }

        public const int TemporaryPortMin = 49152;
        public const int TemporaryPortMax = 65535;

        public static bool TryBindPreferred(int preferredPort, out int boundPort, out bool temporary, out string error)
        {
            return TryBindPreferred(preferredPort, 0, out boundPort, out temporary, out error);
        }

        public static bool TryBindPreferred(int preferredPort, int resumePort, out int boundPort, out bool temporary,
            out string error)
        {
            boundPort = 0;
            temporary = false;
            error = null;
            if (preferredPort > 0 && CanBind(preferredPort))
            {
                boundPort = preferredPort;
                return true;
            }

            if (resumePort >= TemporaryPortMin && resumePort <= TemporaryPortMax &&
                resumePort != preferredPort && CanBind(resumePort))
            {
                boundPort = resumePort;
                temporary = true;
                return true;
            }

            int candidate = FindFreePortInTemporaryRange(preferredPort);
            if (candidate > 0)
            {
                boundPort = candidate;
                temporary = true;
                return true;
            }

            error = "临时端口区间 49152-65535 里没有可用端口";
            return false;
        }

        private static bool CanBind(int port)
        {
            try
            {
                TcpListener probe = new(IPAddress.Loopback, port);
                probe.Start();
                probe.Stop();
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        private static int FindFreePortInTemporaryRange(int avoidPort)
        {
            System.Random random = new();
            for (int attempt = 0; attempt < 48; attempt++)
            {
                int port = random.Next(TemporaryPortMin, TemporaryPortMax + 1);
                if (port == avoidPort)
                    continue;
                if (CanBind(port))
                    return port;
            }

            for (int port = TemporaryPortMin; port <= TemporaryPortMax; port++)
            {
                if (port != avoidPort && CanBind(port))
                    return port;
            }

            return 0;
        }

        private void ListenLoop()
        {
            while (_running)
            {
                HttpListenerContext context;
                try
                {
                    context = _listener.GetContext();
                }
                catch (Exception)
                {
                    if (!_running)
                        return;
                    continue;
                }

                PendingRequest pending = new() { Context = context };
                lock (_gate)
                    _queue.Enqueue(pending);
                pending.Done.WaitOne();
            }
        }

        private void Pump()
        {
            if (_handling)
                return;

            PendingRequest pending = null;
            lock (_gate)
            {
                if (_queue.Count > 0)
                    pending = _queue.Dequeue();
            }

            if (pending == null)
                return;

            _handling = true;
            try
            {
                AgentApi.Handle(pending.Context);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                try
                {
                    AgentApi.WriteError(pending.Context, 500, ex.Message);
                }
                catch (Exception)
                {
                    // 响应可能已经写过。
                }
            }
            finally
            {
                _handling = false;
                pending.Done.Set();
            }
        }

        private sealed class PendingRequest
        {
            public HttpListenerContext Context;
            public readonly ManualResetEvent Done = new(false);
        }

        public static string ReadBody(HttpListenerRequest request)
        {
            if (request == null || !request.HasEntityBody)
                return string.Empty;
            using StreamReader reader = new(request.InputStream, request.ContentEncoding ?? Encoding.UTF8);
            return reader.ReadToEnd();
        }
    }
}
