using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace UnityMcp.Transport
{
    /// <summary>
    /// Servidor WebSocket ligero para el Editor. Acepta una única conexión activa
    /// (el servidor MCP). Cada mensaje entrante se reenvía por <see cref="OnMessage"/>
    /// desde un hilo de fondo; el consumidor es responsable de marshalizar al hilo
    /// principal de Unity.
    /// </summary>
    internal sealed class WebSocketServer : IDisposable
    {
        private TcpListener _listener;
        private Thread _acceptThread;
        private volatile bool _running;
        private WebSocketConnection _connection;
        private readonly object _connLock = new object();

        /// <summary>Se dispara (en hilo de fondo) por cada mensaje de texto recibido.</summary>
        public event Action<string> OnMessage;
        /// <summary>Se dispara cuando un cliente se conecta o desconecta.</summary>
        public event Action<bool> OnConnectionChanged;
        /// <summary>Notifica errores del servidor (para logging en el hilo principal).</summary>
        public event Action<string> OnError;

        public int Port { get; private set; }
        public bool IsRunning => _running;
        public bool HasClient
        {
            get { lock (_connLock) return _connection != null && _connection.IsOpen; }
        }

        public void Start(int port)
        {
            if (_running) return;
            Port = port;
            _listener = new TcpListener(IPAddress.Loopback, port);
            _listener.Start();
            _running = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "UnityMcp-Accept" };
            _acceptThread.Start();
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    var client = _listener.AcceptTcpClient();
                    client.NoDelay = true;
                    var conn = WebSocketConnection.TryAccept(client);
                    if (conn == null)
                    {
                        client.Close();
                        continue;
                    }

                    // Reemplaza cualquier conexión previa: solo un cliente activo.
                    lock (_connLock)
                    {
                        _connection?.Close();
                        _connection = conn;
                    }

                    conn.OnMessage += m => OnMessage?.Invoke(m);
                    conn.OnClose += () =>
                    {
                        lock (_connLock)
                        {
                            if (_connection == conn) _connection = null;
                        }
                        OnConnectionChanged?.Invoke(false);
                    };
                    OnConnectionChanged?.Invoke(true);

                    var readThread = new Thread(conn.ReadLoop)
                    {
                        IsBackground = true,
                        Name = "UnityMcp-Read"
                    };
                    readThread.Start();
                }
                catch (SocketException)
                {
                    // listener detenido
                    break;
                }
                catch (Exception ex)
                {
                    if (_running) OnError?.Invoke("Accept error: " + ex.Message);
                }
            }
        }

        /// <summary>Envía un mensaje de texto al cliente activo (si lo hay).</summary>
        public bool Send(string message)
        {
            WebSocketConnection conn;
            lock (_connLock) conn = _connection;
            if (conn == null || !conn.IsOpen) return false;
            conn.SendText(message);
            return true;
        }

        public void Stop()
        {
            _running = false;
            try { _listener?.Stop(); } catch { /* ignore */ }
            lock (_connLock)
            {
                _connection?.Close();
                _connection = null;
            }
            _listener = null;
        }

        public void Dispose() => Stop();
    }
}
